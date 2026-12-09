using Microsoft.EntityFrameworkCore;
using StudentFeeLedger.Api.Contracts.Requests;
using StudentFeeLedger.Api.Contracts.Responses;
using StudentFeeLedger.Api.Domain.Entities;
using StudentFeeLedger.Api.Domain.Exceptions;
using StudentFeeLedger.Api.Infrastructure.Caching;
using StudentFeeLedger.Api.Infrastructure.Persistence;

namespace StudentFeeLedger.Api.Application.Services;

public interface IProgramService
{
    Task<ProgramResponse> CreateAsync(CreateProgramRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<ProgramResponse>> ListAsync(CancellationToken cancellationToken);
    Task<CourseResponse> UpdateCourseFeeAsync(Guid courseId, UpdateCourseRequest request, CancellationToken cancellationToken);
}

public class ProgramService : IProgramService
{
    private readonly AppDbContext _context;
    private readonly CatalogCache _cache;

    public ProgramService(AppDbContext context, CatalogCache cache)
    {
        _context = context;
        _cache = cache;
    }

    public async Task<ProgramResponse> CreateAsync(CreateProgramRequest request, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var program = new TrainingProgram { Id = Guid.CreateVersion7(), Name = request.Name!.Trim(), CreatedAt = now };

        // Microsecond offsets keep the entered course order stable (list order is created_at, name).
        var index = 0;
        foreach (var c in request.Courses!)
        {
            program.Courses.Add(new Course
            {
                Id = Guid.CreateVersion7(),
                Name = c.Name!.Trim(),
                CurrentFee = c.Fee,
                CreatedAt = now.AddTicks(10 * index++)
            });
        }

        _context.Programs.Add(program);
        await _context.SaveChangesAsync(cancellationToken);
        await _cache.InvalidateAsync(CatalogCache.ProgramsKey);
        return ToResponse(program);
    }

    public Task<IReadOnlyList<ProgramResponse>> ListAsync(CancellationToken cancellationToken) =>
        _cache.GetOrCreateAsync<IReadOnlyList<ProgramResponse>>(CatalogCache.ProgramsKey, async () =>
        {
            var programs = await _context.Programs.AsNoTracking()
                .Include(p => p.Courses)
                .OrderBy(p => p.Name).ThenBy(p => p.CreatedAt)
                .ToListAsync(cancellationToken);
            return programs.Select(ToResponse).ToList();
        }, cancellationToken);

    public async Task<CourseResponse> UpdateCourseFeeAsync(Guid courseId, UpdateCourseRequest request, CancellationToken cancellationToken)
    {
        var course = await _context.Courses.FirstOrDefaultAsync(c => c.Id == courseId, cancellationToken)
            ?? throw ProblemException.NotFound("COURSE_NOT_FOUND", $"Course with ID '{courseId}' was not found.");

        // Only the catalogue price changes: students keep the fee snapshot taken at admission.
        course.CurrentFee = request.Fee;
        await _context.SaveChangesAsync(cancellationToken);
        await _cache.InvalidateAsync(CatalogCache.ProgramsKey);
        return new CourseResponse(course.Id, course.ProgramId, course.Name, course.CurrentFee);
    }

    private static ProgramResponse ToResponse(TrainingProgram p) => new(
        p.Id,
        p.Name,
        p.CreatedAt,
        p.Courses.OrderBy(c => c.CreatedAt).ThenBy(c => c.Name)
            .Select(c => new CourseResponse(c.Id, c.ProgramId, c.Name, c.CurrentFee)).ToList());
}

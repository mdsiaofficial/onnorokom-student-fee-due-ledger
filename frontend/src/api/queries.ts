import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import * as setup from './setup';
import * as students from './students';
import * as reports from './reports';
import { CreatePaymentRequest, CreateProgramRequest, CreateStudentRequest } from './types';

export const keys = {
  branches: ['branches'] as const,
  programs: ['programs'] as const,
  students: ['students'] as const,
  student: (id: string) => ['student', id] as const,
  collections: ['collections'] as const,
  dueReport: ['due-report'] as const,
};

export const useBranchesQuery = () => useQuery({ queryKey: keys.branches, queryFn: setup.fetchBranches });
export const useProgramsQuery = () => useQuery({ queryKey: keys.programs, queryFn: setup.fetchPrograms });

export const useStudentsQuery = (filters: students.StudentFilters) =>
  useQuery({
    queryKey: [...keys.students, filters.name, filters.mobile, filters.branchId, filters.programId],
    queryFn: () => students.fetchStudents(filters),
    enabled: !!filters.branchId,
  });
export const useStudentQuery = (id: string) =>
  useQuery({ queryKey: keys.student(id), queryFn: () => students.fetchStudent(id) });

export const useCollectionsQuery = (branchId: string | null, date: string) =>
  useQuery({
    queryKey: [...keys.collections, branchId, date],
    queryFn: () => reports.fetchCollections(branchId!, date),
    enabled: !!branchId && !!date,
  });
export const useDueReportQuery = (branchId: string | null) =>
  useQuery({
    queryKey: [...keys.dueReport, branchId],
    queryFn: () => reports.fetchDueReport(branchId!),
    enabled: !!branchId,
  });

export const useCreateBranch = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: setup.createBranch,
    onSuccess: () => qc.invalidateQueries({ queryKey: keys.branches }),
  });
};
export const useCreateProgram = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (b: CreateProgramRequest) => setup.createProgram(b),
    onSuccess: () => qc.invalidateQueries({ queryKey: keys.programs }),
  });
};
export const useUpdateCourseFee = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: ({ id, fee }: { id: string; fee: number }) => setup.updateCourseFee(id, fee),
    onSuccess: () => qc.invalidateQueries({ queryKey: keys.programs }),
  });
};

export const useCreateStudent = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (b: CreateStudentRequest) => students.createStudent(b),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: keys.students });
      qc.invalidateQueries({ queryKey: keys.dueReport });
    },
  });
};

// Payments and reversals change the same set of views.
const useMoneyInvalidation = () => {
  const qc = useQueryClient();
  return () => {
    for (const queryKey of [['student'], keys.students, keys.collections, keys.dueReport])
      qc.invalidateQueries({ queryKey });
  };
};

export const useCreatePayment = (studentId: string) => {
  const invalidate = useMoneyInvalidation();
  return useMutation({
    mutationFn: (v: { body: CreatePaymentRequest; key: string }) =>
      students.createPayment(studentId, v.body, v.key),
    onSuccess: invalidate,
  });
};
export const useReversePayment = () => {
  const invalidate = useMoneyInvalidation();
  return useMutation({
    mutationFn: (v: { paymentId: string; reason: string }) =>
      students.reversePayment(v.paymentId, v.reason),
    onSuccess: invalidate,
  });
};

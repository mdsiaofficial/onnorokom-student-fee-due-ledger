using Xunit;

// Disable parallelization across test classes so high-concurrency suites
// (100+ concurrent requests) have full access to the database connection pool
[assembly: CollectionBehavior(DisableTestParallelization = true)]

// Ensure concurrency suites run last
[assembly: TestCaseOrderer("StudentFeeLedger.Tests.PriorityTestOrderer", "StudentFeeLedger.Tests")]
[assembly: TestCollectionOrderer("StudentFeeLedger.Tests.PriorityTestOrderer", "StudentFeeLedger.Tests")]

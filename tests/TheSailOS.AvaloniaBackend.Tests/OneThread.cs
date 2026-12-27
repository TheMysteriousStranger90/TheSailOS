using Xunit.Sdk;
using Xunit.v3;

// The backend draws on one thread, and its caches rely on that.
[assembly: Parallelization(Mode = ParallelMode.None)]

using Xunit.Sdk;
using Xunit.v3;

// One collection after another: the tests beyond the server's limits hold every processor until their timeout, which a
// rendering or a page of a collection running beside them then exceeds too
[assembly: Parallelization(Mode = ParallelMode.None)]
// Aml.Engine keeps every loaded document in one static table (XDocumentWrapper.DocumentTable) and walks it while it
// reads any document. Test classes that run in parallel change the table during that walk, and a random test fails
// with "Collection was modified" or a NullReferenceException. So the tests run one after the other.
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]

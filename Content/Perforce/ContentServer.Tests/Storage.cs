namespace WW.VV.Content.Perforce.ContentServer.Tests
{
    [TestClass]
    public class Core
    {
        [TestMethod]
        public void Classify()
        {
            Assert.IsTrue(StoreFileClassifier.Classify("").MasterType == StoreFileMasterType.UnclassifiedFile);
            Assert.IsTrue(StoreFileClassifier.Classify("a.tmp").MasterType == StoreFileMasterType.UnclassifiedFile);
            Assert.IsTrue(StoreFileClassifier.Classify("a.#tmp").MasterType == StoreFileMasterType.UnclassifiedFile);
            Assert.IsTrue(StoreFileClassifier.Classify("a.#1.tmp").MasterType == StoreFileMasterType.TempFile);
            Assert.IsTrue(StoreFileClassifier.Classify("a.#1.444.tmp").MasterType == StoreFileMasterType.TempFile);
            Assert.IsTrue(StoreFileClassifier.Classify("a.#1.44f4.tmp").MasterType == StoreFileMasterType.UnclassifiedFile);
            Assert.IsTrue(StoreFileClassifier.Classify("a.#1.444.55.tmp").MasterType == StoreFileMasterType.UnclassifiedFile);

            Assert.IsTrue(StoreFileClassifier.Classify("a.#1.444").MasterType == StoreFileMasterType.Keyed);
            Assert.IsTrue(StoreFileClassifier.Classify("a.#1.444").Semantics == StoreFileSemantics.Monolith);

            Assert.IsTrue(StoreFileClassifier.Classify("a.#1.444.frag").MasterType == StoreFileMasterType.Keyed);
            Assert.IsTrue(StoreFileClassifier.Classify("a.#1.444.frag").Semantics == StoreFileSemantics.Content);

            Assert.IsTrue(StoreFileClassifier.Classify("a.#1.444.idx").MasterType == StoreFileMasterType.Keyed);
            Assert.IsTrue(StoreFileClassifier.Classify("a.#1.444.idx").Semantics == StoreFileSemantics.Index);

            Assert.IsTrue(StoreFileClassifier.Classify("a.#3456").MasterType == StoreFileMasterType.Plain);
            Assert.IsTrue(StoreFileClassifier.Classify("a.#3456").Semantics == StoreFileSemantics.Monolith);

            Assert.IsTrue(StoreFileClassifier.Classify("a.#3456.frag").MasterType == StoreFileMasterType.Plain);
            Assert.IsTrue(StoreFileClassifier.Classify("a.#3456.frag").Semantics == StoreFileSemantics.Content);

            Assert.IsTrue(StoreFileClassifier.Classify("a.#3456.idx").MasterType == StoreFileMasterType.Plain);
            Assert.IsTrue(StoreFileClassifier.Classify("a.#3456.idx").Semantics == StoreFileSemantics.Index);
        }
    }
}
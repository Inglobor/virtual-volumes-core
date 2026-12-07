using Microsoft.VisualStudio.TestTools.UnitTesting;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.XPath;

using WW.Common.PathExpressions;

namespace WW.VV.Content.Perforce.Api.Managed.Tests
{
    [TestClass]
    public class ExpressionTests
    {
        [TestMethod]
        public void PatternTests()
        {
            {
                PathExpression<PerforceStreamMappingSematics, PerforceStreamMappingNodeSematics> expression = new();

                expression.GetEffectiveNode(null).SetSemantics(new PerforceStreamMappingNodeSematics());
                expression.GetEffectiveNode(null).Semantics.SetBasePath("//Streams/logical");

                Assert.IsTrue(expression.AddPattern(PxPattern<PerforceStreamMappingSematics, PerforceStreamMappingNodeSematics>.Parse("...", PerforceStreamMappingSematics.Share, '/', "...")));
                Assert.IsTrue(expression.AddPattern(PxPattern<PerforceStreamMappingSematics, PerforceStreamMappingNodeSematics>.Parse("Local/...", PerforceStreamMappingSematics.Isolate, '/', "...")));
                Assert.IsTrue(expression.AddPattern(PxPattern<PerforceStreamMappingSematics, PerforceStreamMappingNodeSematics>.Parse("Resources/...", PerforceStreamMappingSematics.Exclude, '/', "...")));

                {
                    var root = expression.GetEffectiveNode(null);
                    string? physicalPath = root.Semantics.GetPhysicalPathForLogicalPath(root, "/dummy");

                    Assert.IsTrue(string.Equals(physicalPath, "//Streams/logical/dummy"));
                }

                expression.AddPattern(PxPattern<PerforceStreamMappingSematics, PerforceStreamMappingNodeSematics>.Parse("...", PerforceStreamMappingSematics.CreateRedirect("//Streams/physical"), '/', "..."));

                List<string>? path1 = PathExpression<PerforceStreamMappingSematics, PerforceStreamMappingNodeSematics>.ParsePath("/Data/Test1", '/');
                List<string>? path2 = PathExpression<PerforceStreamMappingSematics, PerforceStreamMappingNodeSematics>.ParsePath("/Local/Test2", '/');
                List<string>? path3 = PathExpression<PerforceStreamMappingSematics, PerforceStreamMappingNodeSematics>.ParsePath("/Resources/Test3", '/');

                Assert.IsNotNull(path1);
                Assert.IsNotNull(path2);
                Assert.IsNotNull(path3);

                PathExpressionNode<PerforceStreamMappingSematics, PerforceStreamMappingNodeSematics> node1 = expression.GetEffectiveNode(path1);
                PathExpressionNode<PerforceStreamMappingSematics, PerforceStreamMappingNodeSematics> node2 = expression.GetEffectiveNode(path2);
                PathExpressionNode<PerforceStreamMappingSematics, PerforceStreamMappingNodeSematics> node3 = expression.GetEffectiveNode(path3);

                Assert.IsNotNull(node1);
                Assert.IsNotNull(node2);
                Assert.IsNotNull(node3);

                Assert.IsTrue(node1.Depth == 0);
                Assert.IsTrue(node2.Depth == 1);
                Assert.IsTrue(node3.Depth == 1);

                Assert.IsTrue(node1.Semantics.IsIncluded(path1, node1) == StreamContentInclusionMode.Included);
                Assert.IsTrue(node2.Semantics.IsIncluded(path2, node2) == StreamContentInclusionMode.Included);
                Assert.IsTrue(node3.Semantics.IsIncluded(path3, node3) == StreamContentInclusionMode.Excluded);

                {
                    var root = expression.GetEffectiveNode(null);
                    string? physicalPath = root.Semantics.GetPhysicalPathForLogicalPath(root, "/dummy");

                    Assert.IsTrue(string.Equals(physicalPath, "//Streams/physical/dummy"));
                }
            }
        }
    }
}

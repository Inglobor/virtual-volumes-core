using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace WW.Common.PathExpressions
{
    public class PathExpression<PatternSemantics, NodeSemantics>
        where PatternSemantics : IPatternSemantics<NodeSemantics>
        where NodeSemantics: INodeSemantics
    {
        private readonly PathExpressionNode<PatternSemantics, NodeSemantics> m_Root = new();

        public PathExpression()
        {
        }

        /// <summary>
        /// Adds a pattern to in-progress expression.
        /// </summary>
        /// <param name="pattern">Pattern to be added.</param>
        /// <returns>True iff the pattern was added correctly.</returns>
        public bool AddPattern(PxPattern<PatternSemantics, NodeSemantics> pattern)
        {
            // Individual pattern elements may or may not correspond to _single_ hierarchy level. I need to go through the list and descend into sub-nodes as long as pattern elements relate to specific hierachy node/path. Anything else (non-node elements such as wildcards as well as node elements not representing 1:1 match, e.g. "blah*") triggers adding remainder of the pattern to current node's _filter_ rather than descending further.

            if (pattern.Elements.Count == 0)
            {
                // Invalid pattern
                return false;
            }

            return m_Root.ConsumePattern(pattern, pattern.Elements, 0);
        }

        public static List<string>? ParsePath(string pattern, char separator)
        {
            string[] elements = pattern.Split(new char[] { separator }, StringSplitOptions.RemoveEmptyEntries);

            if (elements.Length == 0)
            {
                return null;
            }

            return elements.ToList();
        }

        public PathExpressionNode<PatternSemantics, NodeSemantics> GetEffectiveNode(List<string>? path)
        {
            return m_Root.GetEffectiveNode(path, 0);
        }
    }

    public class PathExpressionNode<PatternSemantics, NodeSemantics>
        where PatternSemantics : IPatternSemantics<NodeSemantics>
        where NodeSemantics : INodeSemantics
    {
        private NodeSemantics? m_Semantics;

        private readonly PathExpressionNode<PatternSemantics, NodeSemantics>? m_Parent;
        private readonly Dictionary<string, PathExpressionNode<PatternSemantics, NodeSemantics>> m_Children = new();

        public Dictionary<string, PathExpressionNode<PatternSemantics, NodeSemantics>> Children => m_Children;

        public PathExpressionNode(PathExpressionNode<PatternSemantics, NodeSemantics>? parent = null)
        {
            this.m_Parent = parent;
        }

        public NodeSemantics Semantics => m_Semantics!;
        public int Depth => GetDepth();

        protected int GetDepth()
        {
            if (m_Parent == null)
            {
                return 0;
            }

            return (1 + m_Parent.Depth);
        }

        internal bool ConsumePattern(PxPattern<PatternSemantics, NodeSemantics> pattern, List<PxPatternElementBase> elements, int currentIndex)
        {
            if (currentIndex < elements.Count)
            {
                PxPatternElementBase element = elements[currentIndex];

                if (element.IsSpecificSingleLevel(out string? label))
                {
                    // Descend
                    if (m_Children.TryGetValue(label!, out PathExpressionNode<PatternSemantics, NodeSemantics> child) == false)
                    {
                        // TODO: Propagate current patterns?
                        child = m_Children[label!] = new PathExpressionNode<PatternSemantics, NodeSemantics>(this);
                    }

                    return child.ConsumePattern(pattern, elements, currentIndex + 1);
                }
            }

            // TODO: depth of the pattern...?
            if (pattern.Semantics == null)
            {
                throw new NullReferenceException("Pattern semantics not defined");
            }

            m_Semantics = pattern.Semantics.ApplyOn(m_Semantics, elements.GetRange(currentIndex, elements.Count - currentIndex), out bool result);

            return result;
        }

        internal PathExpressionNode<PatternSemantics, NodeSemantics> GetEffectiveNode(List<string>? path, int index)
        {
            if ((path == null) || (index >= path.Count))
            {
                return this;
            }

            string label = path[index];

            if (m_Children.TryGetValue(label, out var node) == false)
            {
                return this;
            }

            return node.GetEffectiveNode(path, index + 1);
        }

#pragma warning disable IDE0060 // Remove unused parameter
        internal string GetPhysicalPathForLogicalPath(List<string>? logicalPath, int index, string basePath)
#pragma warning restore IDE0060 // Remove unused parameter
        {
            if (logicalPath == null)
            {

            }

            throw new NotImplementedException();
        }

        public bool TryGetChildByName(string label, out PathExpressionNode<PatternSemantics, NodeSemantics>? subNode)
        {
            return m_Children.TryGetValue(label, out subNode);
        }

        public void SetSemantics(NodeSemantics semantics)
        {
            m_Semantics = semantics;
        }

        public override string ToString()
        {
            return $"PXn: {Semantics}";
        }

        public bool HasInclusiveSemantics()
        {
            if (Semantics?.HasInclusiveSemantics() == true)
            {
                return true;
            }

            if (m_Children?.Any(c => c.Value.HasInclusiveSemantics()) == true)
            {
                return true;
            }

            return false;
        }
    }

    public class PxPatternBase
    {
        public static PxPatternBase? Parse(string pattern, char separator, string anythingWildcard)
        {
            var elements = ParseElements(pattern, separator, anythingWildcard);

            return (elements != null) ? new PxPatternBase(elements) : null;
        }

        public static List<PxPatternElementBase>? ParseElements(string pattern, char separator, string anythingWildcard)
        {
            string[] elements = pattern.Split(new char[] { separator }, StringSplitOptions.RemoveEmptyEntries);

            if (elements.Length == 0)
            {
                return null;
            }

            List<PxPatternElementBase> patternElements = new();

            foreach (var element in elements)
            {
                if (string.Equals(element, anythingWildcard))
                {
                    patternElements.Add(new PxPatternAnythingElement());
                }
                else if (element.StartsWith(anythingWildcard))
                {
                    patternElements.Add(new PxPatternAnythingElement());
                    patternElements.Add(new PxPatternSuffixElement(name: element.Substring(anythingWildcard.Length)));
                }
                else
                {
                    patternElements.Add(new PxPatternNameElement(element));
                }
            }

            return patternElements;
        }

        public PxPatternBase(List<PxPatternElementBase> elements)
        {
            Elements = elements;
        }

        public List<PxPatternElementBase> Elements { get; set; }
    }

    public interface IPatternSemantics<NodeSemantics> where NodeSemantics : INodeSemantics
    {
        NodeSemantics? ApplyOn(NodeSemantics? m_Semantics, List<PxPatternElementBase> elements, out bool result);
    }

    public interface INodeSemantics
    {
        bool HasInclusiveSemantics();
    }

    public class PxPattern<PatternSemantics, NodeSemantics> : PxPatternBase
        where PatternSemantics : IPatternSemantics<NodeSemantics>
        where NodeSemantics : INodeSemantics
    {
        public PatternSemantics? Semantics { get; private set; }

        protected PxPattern(List<PxPatternElementBase>? elements, PatternSemantics? semantics = default):
            base(elements ?? new())
        {
            Semantics = semantics;
        }

        public static PxPattern<PatternSemantics, NodeSemantics> Parse(string pattern, PatternSemantics semantics, char separator, string anythingWildcard)
        {
            List<PxPatternElementBase>? elements = PxPatternBase.ParseElements(pattern, separator, anythingWildcard);

            return new PxPattern<PatternSemantics, NodeSemantics>(elements, semantics);
        }

        public static new PxPattern<PatternSemantics, NodeSemantics> Parse(string pattern, char separator, string anythingWildcard)
        {
            List<PxPatternElementBase>? elements = PxPatternBase.ParseElements(pattern, separator, anythingWildcard);

            return new PxPattern<PatternSemantics, NodeSemantics>(elements);
        }

        public bool IsMatch(IEnumerable<string> objectPath)
        {
            int objectPathCount = objectPath.Count();

            if ((Elements.Count == 0) || (objectPathCount == 0))
            {
                return false;
            }

            return IsMatchInternal(Elements, 0, objectPath.ToList(), 0, objectPathCount);
        }

        private bool IsMatchInternal(List<PxPatternElementBase> patternElements, int patternElementIndex, IList<string> path, int pathIndex, int pathLength)
        {
            if (patternElementIndex >= patternElements.Count)
            {
                return (pathIndex == pathLength);
            }

            if (pathIndex >= pathLength)
            {
                return false;
            }
            
            PxPatternElementBase currentPattern = patternElements[patternElementIndex];

            if (currentPattern is PxPatternAnythingElement)
            {
                // Try consuming as much as possible
                int remainingPatternBlocks = patternElements.Count - patternElementIndex - 1;
                int maxConsumeCount = pathLength - pathIndex - remainingPatternBlocks;

                for (int consumeCount = maxConsumeCount; consumeCount >= 0; --consumeCount)
                {
                    // Consume X of the path and recurse
                    if (IsMatchInternal(patternElements, patternElementIndex + 1, path, pathIndex + consumeCount, pathLength))
                    {
                        return true;
                    }
                }

                return false;
            }
            else if (currentPattern is PxPatternNameElement name)
            {
                if (name.Name.Contains('*') == false)
                {
                    if (name.Name != path[pathIndex])
                    {
                        return false;
                    }

                    return IsMatchInternal(patternElements, patternElementIndex + 1, path, pathIndex + 1, pathLength);
                }
                else
                {
                    Regex xmatch = new($"^{name.Name.Replace(".", "[.]").Replace("*", ".*")}$");

                    if (xmatch.IsMatch(path[pathIndex]) == false)
                    {
                        return false;
                    }

                    return IsMatchInternal(patternElements, patternElementIndex + 1, path, pathIndex + 1, pathLength);
                }
            }
            // else if suffix-only?

            return true;
            
            throw new NotImplementedException();
        }
    }

    public class PxPatternElementBase
    {
        /// <summary>
        /// Determines whether the element represents concrete single hierarchy level (specific label/name/non-wildcard string/...).
        /// </summary>
        public virtual bool IsSpecificSingleLevel(out string? label)
        {
            label = null;

            return false;
        }

        public virtual string Source => throw new NotImplementedException();
    }

    /// <summary>
    /// Represents path element with specific name.
    /// </summary>
    public class PxPatternNameElement: PxPatternElementBase
    {
        public string Name { get; set; }

        public override bool IsSpecificSingleLevel(out string? label)
        {
            label = Name;

            return true;
        }

        public override string Source => Name;

        public PxPatternNameElement(string name)
        {
            Name = name;
        }
    }
    /// <summary>
    /// Represents path element with specific name.
    /// </summary>
    public class PxPatternSuffixElement : PxPatternElementBase
    {
        public string Name { get; set; }

        public override string Source => $"*{Name}";

        public PxPatternSuffixElement(string name)
        {
            Name = name;
        }

        public override bool IsSpecificSingleLevel(out string? label)
        {
            label = Name;

            return true;
        }
    }

    /// <summary>
    /// Represents path element with specific name.
    /// </summary>
    public class PxPatternAnythingElement : PxPatternElementBase
    {
        public override string Source => "...";
    }
}

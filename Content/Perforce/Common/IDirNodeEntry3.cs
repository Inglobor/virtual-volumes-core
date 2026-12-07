namespace WW.VV.Content.Perforce.ContentServer
{
    public interface IDirNodeEntry3 : INodeEntry3Base
    {
        IDictionary<string, INodeEntry3Base> Children { get; }
    }
    public interface IDepotDirectoryNode4 : INodeEntryBase4
    {
        IList<INodeEntryBase4> Children { get; }
    }
}

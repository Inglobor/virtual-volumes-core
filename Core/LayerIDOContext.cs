namespace WW.VV.Core
{
    /// <summary>
    /// Represents layer as captured within infrastructure directory object the layer is covering (id est the IDO may exist on said layer as well).
    /// </summary>
    class LayerIDOContext
    {
        public LayerIDOContext(LayerBase layer, int sinkDepth)
        {
            Layer = layer;
            SinkDepth = sinkDepth;
        }

        public LayerBase Layer { get; init; }

        /// <summary>
        /// Depth of the IDO sink within the layer - distance from layer root to the IDO (layer root is here or in once of ancestral IDOs).
        /// </summary>
        public int SinkDepth { get; init; }

    }
}
namespace WW.VV.Layers.Filter
{
    public abstract class ObjectConfigurationBase
    {
        public string? Name { get; set; }

        internal abstract ObjectConfigurationBase Clone();
    }
}

namespace WW.VV.Dev.Hosting.Server
{
    public partial class Program
    {
        public static async Task Main(string[] args)
        {
            PInvoke.PreInitialize();

            Console.WriteLine("Initialized, press a key for exit");
            Console.ReadKey();
        }
    }
}

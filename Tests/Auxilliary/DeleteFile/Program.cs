// See https://aka.ms/new-console-template for more information
public static class EntryPoint
{
    public static void Main(string[] args)
    {
        string path = @"c:\\don_jester_triple";

        for (int index = 0; index < 100; ++index)
        {
            File.WriteAllText(path, "Content!");
            File.Delete(path);
        }
    }
}
namespace Ebadanie;

public static class ApplicationVersion
{
    public static string Current
    {
        get
        {
            var version = typeof(ApplicationVersion).Assembly.GetName().Version
                ?? throw new InvalidOperationException("The application assembly has no version.");
            return version.ToString(3);
        }
    }
}

namespace Ebadanie.Data;

public static class DatabaseStartupPolicy
{
    public static void ValidateStartupOperations(
        bool resetOnStartup,
        bool autoMigrate)
    {
        if (resetOnStartup)
        {
            throw new InvalidOperationException(
                "Startup database resets are disabled. Use a reviewed, explicit database procedure instead.");
        }

        if (autoMigrate)
        {
            throw new InvalidOperationException(
                "Automatic database migrations are disabled. Use a reviewed, explicit migration procedure instead.");
        }
    }
}

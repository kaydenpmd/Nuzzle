using System.Reflection;
using Xunit;

internal static class Runner
{
    private static int Main()
    {
        int passed = 0, failed = 0;
        foreach (var type in typeof(Runner).Assembly.GetTypes().OrderBy(t => t.FullName))
        {
            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (method.GetCustomAttribute<FactAttribute>() is null) continue;
                try
                {
                    // An async test hands back a Task; it has passed when that has finished.
                    if (method.Invoke(Activator.CreateInstance(type), null) is Task running)
                        running.GetAwaiter().GetResult();
                    passed++;
                }
                catch (Exception ex)
                {
                    var cause = ex is TargetInvocationException { InnerException: { } inner } ? inner : ex;
                    failed++;
                    Console.WriteLine($"FAILED {type.Name}.{method.Name}\n  {cause.GetType().Name}: {cause.Message}\n");
                }
            }
        }
        Console.WriteLine($"{passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }
}

using FrameworkTesting.Testing;
using System.Diagnostics;
using System.Reflection;

try
{
    string? assemblyPath = args.FirstOrDefault(a => !a.StartsWith("--"));
    Assembly testAssembly;

    if (assemblyPath is not null)
    {
        Console.WriteLine($"Загрузка сборки: {assemblyPath}");
        testAssembly = Assembly.LoadFrom(assemblyPath);
    }
    else
    {
        testAssembly = Assembly.Load("AppTest");
    }

    Console.WriteLine("*******************************************************");
    Console.WriteLine("                ЗАПУСК ТЕСТОВ (ЛР 1)                   ");
    Console.WriteLine("*******************************************************");

    var runner = new TestRunner();
    var sw = Stopwatch.StartNew();
    var results = await runner.RunAllAsync(testAssembly);
    sw.Stop();

    Console.WriteLine($"  Время выполнения: {sw.ElapsedMilliseconds} мс");
    return results.Any(r => r.Failed > 0 || r.Errors > 0) ? 1 : 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Критическая ошибка: {ex.Message}");
    Console.Error.WriteLine(ex.StackTrace);
    return 2;
}

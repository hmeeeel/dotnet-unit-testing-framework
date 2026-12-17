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
    Console.WriteLine("                ПОСЛЕДОВАТЕЛЬНЫЙ ЗАПУСК                ");
    Console.WriteLine("*******************************************************");

    var optionsSeq = new TestRunnerOptions { MaxDegreeOfParallelism = 1, ParallelizeMethods = false };
    var runnerSeq  = new TestRunner(optionsSeq);

    var sw1      = Stopwatch.StartNew();
    var results1 = await runnerSeq.RunAllAsync(testAssembly);
    sw1.Stop();

    Console.WriteLine($"  Время (последовательно): {sw1.ElapsedMilliseconds} мс");
    Console.WriteLine();

    Console.WriteLine("*******************************************************");
    Console.WriteLine("           ПАРАЛЛЕЛЬНЫЙ ЗАПУСК (Task.Run)              ");
    Console.WriteLine("*******************************************************");

    var optionsPar = new TestRunnerOptions { MaxDegreeOfParallelism = 4, ParallelizeMethods = true };
    var runnerPar  = new TestRunner(optionsPar);

    var sw2      = Stopwatch.StartNew();
    var results2 = await runnerPar.RunAllAsync(testAssembly);
    sw2.Stop();

    Console.WriteLine($"  Время (параллельно Task.Run): {sw2.ElapsedMilliseconds} мс");
    Console.WriteLine();

    Console.WriteLine("*******************************************************");
    Console.WriteLine("                  СРАВНЕНИЕ ВРЕМЁН                     ");
    Console.WriteLine("*******************************************************");
    Console.WriteLine($"  Последовательно:      {sw1.ElapsedMilliseconds} мс");
    Console.WriteLine($"  Параллельно (Task):   {sw2.ElapsedMilliseconds} мс");

    if (sw2.ElapsedMilliseconds < sw1.ElapsedMilliseconds && sw2.ElapsedMilliseconds > 0)
    {
        double su2 = (double)sw1.ElapsedMilliseconds / sw2.ElapsedMilliseconds;
        Console.WriteLine($"  Ускорение Task.Run:   *{su2:F2}");
    }

    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Критическая ошибка: {ex.Message}");
    Console.Error.WriteLine(ex.StackTrace);
    return 2;
}

using FrameworkTesting.Assert;
using FrameworkTesting.Attributes;
using System.Diagnostics;
using System.Reflection;

namespace FrameworkTesting.Testing
{
    public class TestRunner
    {
        private readonly TextWriter _output;

        private int _totalPassed;
        private int _totalFailed;
        private int _totalSkipped;
        private int _totalErrors;

        public TestRunner()
        {
            _output = Console.Out;
        }

        public async Task<List<TestClassResult>> RunAllAsync(Assembly assembly)
        {
            _totalPassed = _totalFailed = _totalSkipped = _totalErrors = 0;

            var testClasses = DiscoverClasses(assembly);

            _output.WriteLine($"  Запуск тестов из: {assembly.GetName().Name}");
            _output.WriteLine($"  Найдено классов: {testClasses.Count}");

            var allResults = new List<TestClassResult>();

            foreach (var cls in testClasses)
            {
                var classResult = await RunClassAsync(cls);
                allResults.Add(classResult);
            }

            PrintSummary(allResults);
            return allResults;
        }

        public async Task<TestClassResult> RunClassAsync(Type testClass)
        {
            var classAttr     = testClass.GetCustomAttribute<TestClassAttribute>()!;
            var categoryLabel = classAttr.Category is not null ? $" [{classAttr.Category}]" : "";
            var classResult   = new TestClassResult { ClassName = testClass.Name };

            _output.WriteLine($"  {testClass.Name}{categoryLabel}");

            bool isShared      = testClass.GetCustomAttribute<SharedContextAttribute>() is not null;
            var setupMethod    = FindMethodWithAttribute<TestSetupAttribute>(testClass);
            var teardownMethod = FindMethodWithAttribute<TestTeardownAttribute>(testClass);

            var testMethods = testClass.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(m => m.GetCustomAttribute<TestMethodAttribute>() is not null)
                .OrderBy(m => m.Name)
                .ToList();

            object? sharedContext = isShared ? CreateInstance(testClass) : null;

            var classWatch = Stopwatch.StartNew();
            await RunMethodsSequentialAsync(testClass, testMethods, isShared, sharedContext,
                                            setupMethod, teardownMethod, classResult);
            classWatch.Stop();
            classResult.Duration = classWatch.Elapsed;

            _output.WriteLine($"   {classResult}");
            _output.WriteLine(string.Empty);
            return classResult;
        }

        private async Task RunMethodsSequentialAsync(
            Type testClass, List<MethodInfo> testMethods,
            bool isShared, object? sharedContext,
            MethodInfo? setupMethod, MethodInfo? teardownMethod,
            TestClassResult classResult)
        {
            foreach (var method in testMethods)
            {
                var dataRows = method.GetCustomAttributes<DataRowAttribute>().ToList();

                if (dataRows.Count > 0)
                {
                    foreach (var row in dataRows)
                    {
                        object? instance = isShared ? sharedContext : CreateInstance(testClass);
                        if (instance is null)
                        {
                            var err = CreateInstanceErrorResult(testClass.Name, method.Name);
                            classResult.Results.Add(err);
                            IncrementCounter(err.Status);
                            continue;
                        }
                        var dn     = row.DisplayName ?? BuildParameterizedDisplayName(method, row.Values);
                        var result = await RunParameterizedTestAsync(
                            instance, method, row.Values, dn, setupMethod, teardownMethod);
                        classResult.Results.Add(result);
                        IncrementCounter(result.Status);
                        _output.WriteLine($"   {result}");
                    }
                }
                else
                {
                    object? instance = isShared ? sharedContext : CreateInstance(testClass);
                    if (instance is null)
                    {
                        var err = CreateInstanceErrorResult(testClass.Name, method.Name);
                        classResult.Results.Add(err);
                        IncrementCounter(err.Status);
                        continue;
                    }
                    var result = await RunTestMethodAsync(instance, method, setupMethod, teardownMethod);
                    classResult.Results.Add(result);
                    IncrementCounter(result.Status);
                    _output.WriteLine($"   {result}");
                }
            }
        }

        private async Task<TestMethodResult> RunTestMethodAsync(
            object instance, MethodInfo method,
            MethodInfo? setupMethod, MethodInfo? teardownMethod)
        {
            var methodAttr     = method.GetCustomAttribute<TestMethodAttribute>()!;
            var ignoreAttr     = method.GetCustomAttribute<IgnoreAttribute>();
            var expectedExAttr = method.GetCustomAttribute<ExpectedExceptionAttribute>();
            var displayName    = methodAttr.DisplayName ?? method.Name;
            var startTime      = DateTime.UtcNow;

            if (ignoreAttr is not null)
                return new TestMethodResult
                {
                    ClassName   = instance.GetType().Name, MethodName = method.Name,
                    DisplayName = displayName, Status = TestStatus.Skipped, Duration = TimeSpan.Zero
                };

            try { if (setupMethod is not null) await InvokeAsync(instance, setupMethod, null); }
            catch (Exception ex)
            {
                return ErrorResult(instance, method, displayName, startTime,
                    $"Setup упал: {ex.InnerException?.Message ?? ex.Message}");
            }

            var result = await ExecuteMethodAsync(instance, method, null, displayName, startTime, expectedExAttr);

            try { if (teardownMethod is not null) await InvokeAsync(instance, teardownMethod, null); }
            catch (Exception ex)
            {
                _output.WriteLine($"   Teardown упал для {method.Name}: " +
                                  $"{ex.InnerException?.Message ?? ex.Message}");
            }

            return result;
        }

        private async Task<TestMethodResult> RunParameterizedTestAsync(
            object instance, MethodInfo method, object?[] args, string displayName,
            MethodInfo? setupMethod, MethodInfo? teardownMethod)
        {
            var ignoreAttr     = method.GetCustomAttribute<IgnoreAttribute>();
            var expectedExAttr = method.GetCustomAttribute<ExpectedExceptionAttribute>();
            var startTime      = DateTime.UtcNow;

            if (ignoreAttr is not null)
                return new TestMethodResult
                {
                    ClassName   = instance.GetType().Name, MethodName = method.Name,
                    DisplayName = displayName, Status = TestStatus.Skipped, Duration = TimeSpan.Zero
                };

            try { if (setupMethod is not null) await InvokeAsync(instance, setupMethod, null); }
            catch (Exception ex)
            {
                return ErrorResult(instance, method, displayName, startTime,
                    $"Setup упал: {ex.InnerException?.Message ?? ex.Message}");
            }

            var result = await ExecuteMethodAsync(instance, method, args, displayName, startTime, expectedExAttr);

            try { if (teardownMethod is not null) await InvokeAsync(instance, teardownMethod, null); }
            catch (Exception ex)
            {
                _output.WriteLine($"   Teardown упал для {method.Name}: " +
                                  $"{ex.InnerException?.Message ?? ex.Message}");
            }

            return result;
        }

        private static async Task<TestMethodResult> ExecuteMethodAsync(
            object instance, MethodInfo method, object?[]? args,
            string displayName, DateTime startTime,
            ExpectedExceptionAttribute? expectedExAttr)
        {
            try { await InvokeAsync(instance, method, args); }
            catch (Exception rawEx)
            {
                return HandleTestException(rawEx, instance, method, displayName, startTime, expectedExAttr);
            }

            if (expectedExAttr is not null)
                return FailedResult(instance, method, displayName, startTime,
                    $"Ожидалось исключение {expectedExAttr.ExceptionType.Name}, " +
                    $"но оно не было выброшено");

            return new TestMethodResult
            {
                ClassName   = instance.GetType().Name,
                MethodName  = method.Name,
                DisplayName = displayName,
                Status      = TestStatus.Passed,
                Duration    = DateTime.UtcNow - startTime
            };
        }

        private static List<Type> DiscoverClasses(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes()
                    .Where(t => t.GetCustomAttribute<TestClassAttribute>() is not null
                                && t.GetCustomAttribute<IgnoreAttribute>() is null)
                    .OrderBy(t => t.Name)
                    .ToList();
            }
            catch (ReflectionTypeLoadException ex)
            {
                throw new TestFrameworkException(
                    $"Не удалось загрузить типы из '{assembly.GetName().Name}': " +
                    $"{ex.LoaderExceptions.FirstOrDefault()?.Message}", ex);
            }
        }

        private static TestMethodResult HandleTestException(
            Exception rawEx, object instance, MethodInfo method,
            string displayName, DateTime startTime,
            ExpectedExceptionAttribute? expectedExAttr)
        {
            var ex = rawEx is TargetInvocationException tie ? tie.InnerException ?? tie : rawEx;

            if (expectedExAttr is not null)
            {
                if (expectedExAttr.ExceptionType.IsInstanceOfType(ex))
                {
                    if (expectedExAttr.MessageContains is not null &&
                        !ex.Message.Contains(expectedExAttr.MessageContains,
                                             StringComparison.OrdinalIgnoreCase))
                    {
                        return FailedResult(instance, method, displayName, startTime,
                            $"Исключение {ex.GetType().Name} выброшено, " +
                            $"но сообщение \"{ex.Message}\" " +
                            $"не содержит \"{expectedExAttr.MessageContains}\"");
                    }
                    return new TestMethodResult
                    {
                        ClassName   = instance.GetType().Name,
                        MethodName  = method.Name,
                        DisplayName = displayName,
                        Status      = TestStatus.Passed,
                        Duration    = DateTime.UtcNow - startTime
                    };
                }
                return FailedResult(instance, method, displayName, startTime,
                    $"Ожидалось {expectedExAttr.ExceptionType.Name}, " +
                    $"но выброшено {ex.GetType().Name}: {ex.Message}");
            }

            if (ex is AssertException afe)
                return FailedResult(instance, method, displayName, startTime, afe.Message, afe);

            return FailedResult(instance, method, displayName, startTime,
                $"{ex.GetType().Name}: {ex.Message}", ex);
        }

        private void IncrementCounter(TestStatus status)
        {
            switch (status)
            {
                case TestStatus.Passed:  _totalPassed++;  break;
                case TestStatus.Failed:  _totalFailed++;  break;
                case TestStatus.Skipped: _totalSkipped++; break;
                case TestStatus.Error:   _totalErrors++;  break;
            }
        }

        private static object? CreateInstance(Type type)
        {
            try { return Activator.CreateInstance(type); }
            catch { return null; }
        }

        private static MethodInfo? FindMethodWithAttribute<TAttr>(Type type)
            where TAttr : Attribute =>
            type.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .FirstOrDefault(m => m.GetCustomAttribute<TAttr>() is not null);

        private static async Task InvokeAsync(object instance, MethodInfo method, object?[]? args)
        {
            var result = method.Invoke(instance, args);
            if (result is Task task) await task;
        }

        private static TestMethodResult FailedResult(
            object instance, MethodInfo method, string displayName,
            DateTime start, string error, Exception? ex = null) => new()
        {
            ClassName    = instance.GetType().Name,
            MethodName   = method.Name,
            DisplayName  = displayName,
            Status       = TestStatus.Failed,
            Duration     = DateTime.UtcNow - start,
            ErrorMessage = error,
            Exception    = ex
        };

        private static TestMethodResult ErrorResult(
            object instance, MethodInfo method, string displayName,
            DateTime start, string error) => new()
        {
            ClassName    = instance.GetType().Name,
            MethodName   = method.Name,
            DisplayName  = displayName,
            Status       = TestStatus.Error,
            Duration     = DateTime.UtcNow - start,
            ErrorMessage = error
        };

        private static TestMethodResult CreateInstanceErrorResult(
            string className, string methodName) => new()
        {
            ClassName    = className,
            MethodName   = methodName,
            DisplayName  = methodName,
            Status       = TestStatus.Error,
            ErrorMessage = $"Не удалось создать экземпляр {className}"
        };

        private static string BuildParameterizedDisplayName(MethodInfo method, object?[] values)
        {
            var args = string.Join(", ", values.Select(v => v?.ToString() ?? "null"));
            return $"{method.Name}({args})";
        }

        private void PrintSummary(List<TestClassResult> allResults)
        {
            int total     = _totalPassed + _totalFailed + _totalSkipped + _totalErrors;
            var totalTime = TimeSpan.FromTicks(allResults.Sum(r => r.Duration.Ticks));

            _output.WriteLine("  ИТОГИ:");
            _output.WriteLine($"  Всего:     {total}");
            _output.WriteLine($"  Прошло:    {_totalPassed}");
            _output.WriteLine($"  Упало:     {_totalFailed}");
            _output.WriteLine($"  Пропущено: {_totalSkipped}");
            _output.WriteLine($"  Ошибки:    {_totalErrors}");
            _output.WriteLine($"  Время:     {TestMethodResult.FormatMs(totalTime)}");
        }
    }
}

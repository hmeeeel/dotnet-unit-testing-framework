# Custom Unit Testing Framework & Dynamic Thread Pool

Учебный проект на **C# / .NET 9.0**. Проект представляет собой поэтапную разработку собственного фреймворка модульного тестирования, его многопоточную оптимизацию, создание собственного динамического пула потоков на низкоуровневых примитивах синхронизации и расширение функциональности (итераторы, события, делегаты фильтрации и разбор деревьев выражений).

---

## Структура решения

Решение [`SolutionSPP/SolutionSPP.sln`](SolutionSPP/SolutionSPP.sln) включает 6 проектов:

| Проект | Назначение |
| --- | --- |
| `FrameworkTesting` | Собственная библиотека тестирования: атрибуты, класс проверок `Assert`, `TestRunner`, генераторы данных (`yield return`) и система фильтрации тестов |
| `App` | Тестируемый проект — движок бизнес-правил `RulesEngine<TContext>` (на примере кредитного скоринга `Model`) |
| `AppTest` | Набор тестов (12 тестовых классов), демонстрирующий все возможности фреймворка и проверяющий `App` и `CustomThreadPool` |
| `CustomThreadPool` | Модуль собственного динамического пула потоков (`DynamicThreadPool`, `DynamicThreadPoolWithEvents`) и система событий жизненного цикла |
| `ConsoleRunner` | Консольное приложение с интерактивным меню для запуска тестов и демонстрации возможностей фреймворка |
| `LoadSimulat` | Программа моделирования неравномерной нагрузки на динамический пул потоков и бенчмарк производительности |


---

## Реализованные возможности по лабораторным работам

### Лабораторная работа 1 — Собственное средство автоматизации тестирования

*ТЗ: [`СПП_1_лабораторная.pdf`](СПП_1_лабораторная.pdf)*

- **Атрибуты (`FrameworkTesting.Attributes`):**
  - `[TestClass(Category, Description)]` — маркировка тестового класса;
  - `[TestMethod(DisplayName)]` — маркировка тестового метода;
  - `[DataRow(params values, DisplayName)]` — параметризованные тесты;
  - `[ExpectedException(Type, MessageContains)]` — проверка ожидаемого исключения;
  - `[Ignore]` — пропуск тестового класса или метода;
  - `[TestSetup]` / `[TestTeardown]` — подготовка и очистка контекста перед/после каждого теста;
  - `[SharedContext]` *(дополнительное задание)* — один общий экземпляр тестового класса для всех его методов;
  - `[Timeout(ms)]`, `[Category]`, `[Priority]` — дополнительные метаданные и ограничения.
- **Проверки (`FrameworkTesting.Assert.Assert` — 17 методов):**
  `AreEqual`, `AreNEqual`, `IsTrue`, `IsFalse`, `IsNull`, `IsNotNull`, `Throws`, `ThrowsAsync`, `Contains`, `DoesNotContain`, `GreaterThan`, `LessThan`, `IsInstanceOf`, `StringContains`, `HasCount`, `AreEqualWithDelta`, а также `That` (Expression Trees из ЛР 4).
- **Обработка ошибок:** собственные исключения `AssertException` и `TestFrameworkException`, статусы выполнения `Passed`, `Failed`, `Skipped`, `Error`.
- **Асинхронность:** поддержка асинхронных тестовых методов (`async Task`).
- **Тестируемый проект (`App`):** движок бизнес-правил `RulesEngine<TContext>` с поддержкой версионности правил по датам (`AgeCheck` v1 / `AgeCheck2` v2), приоритетов, зависимостей (топологическая сортировка по алгоритму Кана), проверки на циклические зависимости через DFS и набора кредитных правил (`AgeCheck`, `IncomeCheck`, `DebtToIncomeCheck`, `ApprovalCheck`).

### Лабораторная работа 2 — Многопоточная оптимизация фреймворка

*ТЗ: [`СПП_2_лабораторная.pdf`](СПП_2_лабораторная.pdf)*

- **Параллельный запуск:** выполнение тестовых классов в нескольких потоках через `Task.Run` в `TestRunner.RunAllAsync`.
- **Конфигурация параллелизма (`TestRunnerOptions`):** ограничение `MaxDegreeOfParallelism` с использованием `SemaphoreSlim`.
- **Параллелизм на уровне методов** *(дополнительное задание)*: флаг `ParallelizeMethods` в `TestRunnerOptions` (для классов с `[SharedContext]` методы автоматически выполняются последовательно для сохранности состояния).
- **Синхронизация вывода и счётчиков:** потокобезопасная запись в консоль (`lock`) с выводом идентификатора потока `[Txx]` и атомарный подсчёт итогов через `Interlocked`.
- **Ограничение времени (`[Timeout]`):** принудительное прерывание просроченных тестов через `CancellationTokenSource` и `Task.WaitAsync`, с передачей `CancellationToken` в тестовый метод при его наличии в сигнатуре.
- **Сравнение эффективности:** в `ConsoleRunner` предусмотрен прогон всех тестов в последовательном и параллельном режимах с расчётом коэффициента ускорения.

### Лабораторная работа 3 — Собственный динамический пул потоков

*ТЗ: [`СПП_лабораторная_3.pdf`](СПП_лабораторная_3.pdf)*

- **Реализация без системных пулов (`CustomThreadPool.DynamicThreadPool`):** управление рабочими потоками выполняется напрямую через `Thread`, `Monitor` (`Wait`/`Pulse`/`PulseAll`), `lock` и `Interlocked`, без использования `ThreadPool` и `Task.Run`.
- **Настраиваемые параметры (`ThreadPoolOptions`):**
  - `MinThreads` / `MaxThreads` — минимальное и максимальное количество потоков;
  - `ScaleUpWaitMs` — порог времени ожидания задачи в очереди для масштабирования вверх;
  - `IdleTimeoutMs` — таймаут простоя потока перед адаптивным сжатием;
  - `MonitorIntervalMs` — периодичность проверки состояния пула;
  - `HangThresholdMs` — порог обнаружения зависшего потока.
- **Динамическое масштабирование и сжатие:** мониторинговый поток автоматически добавляет рабочие потоки при росте очереди (когда нет свободных потоков) или долгом ожидании задач и корректно завершает простаивающие потоки сверх `MinThreads`.
- **Отказоустойчивость:** перехват исключений в задачах с логированием и восстановлением минимального числа рабочих потоков.
- **Замена зависших потоков** *(дополнительное задание)*: отслеживание активности рабочих потоков по `heartbeat`, отмена зависшего потока через `CancellationTokenSource` и запуск нового потока на замену.
- **Интеграция с `TestRunner`:** метод `TestRunner.RunAllWithPoolAsync` позволяет выполнять тестовые классы через собственный `DynamicThreadPool`.
- **Моделирование неравномерной нагрузки (`LoadSimulat`):**
  1. **Фаза 1 (Прогрев):** 5 задач по одной с интервалом 600 мс (пул на `MinThreads`).
  2. **Фаза 2 (Пиковая нагрузка):** 50 задач подряд (расширение пула до `MaxThreads`).
  3. **Фаза 3 (Бездействие):** пауза 8 с (адаптивное сжатие обратно к `MinThreads`).
  4. **Фаза 4 (Единичные подачи):** 5 задач с интервалом 2 с.
  5. **Бенчмарк:** сравнение последовательного выполнения 20 задач с выполнением через `DynamicThreadPool`.

### Лабораторная работа 4 — Итераторы, события, фильтрация и Expression Trees

*ТЗ: [`СПП_4_лабораторная.pdf`](СПП_4_лабораторная.pdf)*

- **Параметризованные генераторы на итераторах (`FrameworkTesting.DataProviders.TestDataProviders`):**
  генерация тест-кейсов с помощью `yield return` — граничные значения (`AgeBoundaryValues`, `IncomeBoundaryValues`), сценарии (`CreditScenarios`), комбинаторный итератор (`AgeCombined`), фильтрующий итератор (`PositiveIncomeCases`) и бесконечный генератор (`RandomScenariosInfinite`).
- **Система событий жизненного цикла пула (`CustomThreadPool.Events`):**
  - `DynamicThreadPoolWithEvents` реализует интерфейс `IPoolLifecycleEvents` с событиями `LifecycleEvent`, `ThreadCreatedEvent`, `ThreadTerminatedEvent`, `PoolScalingEvent`, `ErrorEvent`;
  - перечисление `PoolEventType` и аргументы `PoolLifecycleEventArgs`;
  - готовые подписчики: `PoolEventAggregator` (сбор сводной статистики) и `PoolEventLogger` (логирование в консоль и/или файл).
- **Фильтрация тестов через делегаты (`FrameworkTesting.Filtering`):**
  - делегат `TestFilterDelegate` и контекст `TestFilterContext`;
  - набор готовых фильтров и логических комбинаторов в `TestFilters`: `ByCategory`, `ByCategories`, `ByClassName`, `ByMethodName`, `NotIgnored`, `Parameterized`, `WithTimeout`, `ExpectsException`, `And`, `Or`, `Not`, `AndAll`, `OrAny`, `Custom`;
  - Fluent API `TestFilterBuilder` и методы расширения `ApplyClassFilter` / `ApplyFilter`.
- **Разбор деревьев выражений** *(дополнительное задание)*:
  метод `Assert.That(Expression<Func<bool>> expression, string? message = null)` при провале проверки рекурсивно разбирает дерево выражений (бинарные и унарные операции, обращение к полям/свойствам, константы, вызовы методов) и формирует детальный отчёт со значениями всех операндов, операторами и структурой выражения.

---

## Требования

- [.NET 9.0 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)

---

## Сборка и запуск

### Сборка всего решения

```bash
dotnet build SolutionSPP/SolutionSPP.sln
```

### Запуск консольного раннера (`ConsoleRunner`)

```bash
dotnet run --project SolutionSPP/ConsoleRunner
```

При желании можно передать путь к внешней тестовой сборке первым аргументом:

```bash
dotnet run --project SolutionSPP/ConsoleRunner -- path/to/TestAssembly.dll
```

В интерактивном меню `ConsoleRunner` доступны режимы:
1. Демонстрация итераторов (`yield return`).
2. Демонстрация событий жизненного цикла пула потоков (`events`).
3. Демонстрация фильтрации тестов с помощью делегатов (`TestFilters` / `TestFilterBuilder`).
4. Запуск тестов категории `ExpressionTrees` (`Assert.That`).
5. Запуск всех тестов в 3 режимах (последовательно, `Task.Run`, `DynamicThreadPool`) со сравнением времени.

### Запуск симулятора нагрузки (`LoadSimulat`)

```bash
dotnet run --project SolutionSPP/LoadSimulat
```

Запускает 4-фазный сценарий неравномерной нагрузки (60 задач с мониторингом состояния пула в реальном времени) и последующее сравнение производительности последовательного выполнения и `DynamicThreadPool`.

---

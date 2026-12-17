using FrameworkTesting.Attributes;
using FrameworkTesting.Assert;
using System.Linq.Expressions;
using App;

namespace AppTest.Tests
{
    
    [TestClass(Category = "ExpressionTrees", Description = "Демонстрация деревьев выражений")]
    public class ExpressionTreeTests
    {

        [TestMethod("Пример из лекции")]
        public void ExprTreeConstruction()
        {
            ParameterExpression numParam = Expression.Parameter(typeof(int), "num");
            ConstantExpression five = Expression.Constant(5, typeof(int));
            BinaryExpression numLessThanFive = Expression.LessThan(numParam, five);
            Expression<Func<int, bool>> lambda = Expression.Lambda<Func<int, bool>>(
                numLessThanFive, numParam);
            
            Console.WriteLine($"1. Параметр: {numParam} (тип: {numParam.Type.Name})");
            Console.WriteLine($"2. Константа: {five.Value}");
            Console.WriteLine($"3. Операция: {numLessThanFive.NodeType}");
            Console.WriteLine($"4. Лямбда: {lambda}");
            
            Func<int, bool> function = lambda.Compile();
            
            Console.WriteLine($"\nРезультаты:");
            Console.WriteLine($"function(3) = {function(3)}");
            Console.WriteLine($"function(7) = {function(7)}");
            
            Assert.That(() => function(3));
            Assert.That(() => !function(7));
        }


        [TestMethod("Правила пришли из БД - Age >= 18 AND Income > 50000")]
        public void ExprTree_DynamicRuleCreation()
        {
            Model model = new Model { Age = 25, Income = 60_000m };
            
            ParameterExpression param = Expression.Parameter(typeof(Model), "m"); // то что пришло
            
            MemberExpression ageProperty = Expression.Property(param, nameof(Model.Age));
            BinaryExpression ageCheck = Expression.GreaterThanOrEqual(ageProperty, Expression.Constant(18));

            MemberExpression incomeProperty = Expression.Property(param, nameof(Model.Income));
            BinaryExpression incomeCheck = Expression.GreaterThan(incomeProperty, Expression.Constant(50_000m));
            
            BinaryExpression combined = Expression.AndAlso(ageCheck, incomeCheck);
            
            Expression<Func<Model, bool>> lambda = Expression.Lambda<Func<Model, bool>>(combined, param);
            Func<Model, bool> compiledRule = lambda.Compile();
            
            bool result = compiledRule(model);
            
            Console.WriteLine($"Правило (динамическое): {lambda}");
           // Console.WriteLine($"Результат: {result}");
            
            Assert.That(() => result == true, "Динамическое правило должно пройти");
        }

        // ПРОВАЛ
        [TestMethod("Комплексное правило с детальной диагностикой")]
        public void ExprTree_ComplexBusinessRule()
        {
            Model applicant = new Model 
            { 
                ApplicantName = "Иван Петров",
                Age = 17, // мал
                Income = 75_000m, 
                DebtAmount = 15_000m 
            };
            
            Expression<Func<bool>> creditRule = () =>
                applicant.Age >= 18 &&
                applicant.Age <= 65 && 
                applicant.Income > 50_000m && 
                (applicant.DebtAmount / applicant.Income) < 0.4m &&
                applicant.ApplicantName.Length > 0;
            
            Assert.That(creditRule, "Комплексная проверка заявителя на кредит");
        }

        [TestMethod("Комплексное правило - ручная сборка дерева")]
        public void ExprTree_ComplexBusinessRule_Lecture()
        {
            Model applicant = new Model
            {
                ApplicantName = "Иван Петров",
                Age = 17,  
                Income = 75_000m,
                DebtAmount = 15_000m
            };

            //ParameterExpression param = Expression.Parameter(typeof(Model), "a");
            ConstantExpression param = Expression.Constant(applicant);
            MemberExpression ageProperty = Expression.Property(param, nameof(Model.Age));
            ConstantExpression minAge = Expression.Constant(18);
            BinaryExpression ageCheckMin = Expression.GreaterThanOrEqual(ageProperty, minAge);

            ConstantExpression maxAge = Expression.Constant(65);
            BinaryExpression ageCheckMax = Expression.LessThanOrEqual(ageProperty, maxAge);

            MemberExpression incomeProperty = Expression.Property(param, nameof(Model.Income));
            ConstantExpression minIncome = Expression.Constant(50_000m);
            BinaryExpression incomeCheck = Expression.GreaterThan(incomeProperty, minIncome);

            // (a.DebtAmount / a.Income) < 0.4
            MemberExpression debtProperty = Expression.Property(param, nameof(Model.DebtAmount));
            BinaryExpression division = Expression.Divide(debtProperty, incomeProperty);
            ConstantExpression maxRatio = Expression.Constant(0.4m);
            BinaryExpression ratioCheck = Expression.LessThan(division, maxRatio);

            MemberExpression nameProperty = Expression.Property(param, nameof(Model.ApplicantName));
            MemberExpression lengthProperty = Expression.Property(nameProperty, nameof(string.Length));
            ConstantExpression zero = Expression.Constant(0);
            BinaryExpression nameCheck = Expression.GreaterThan(lengthProperty, zero);

            BinaryExpression combined =
                Expression.AndAlso(
                    Expression.AndAlso(
                        Expression.AndAlso(
                            Expression.AndAlso(ageCheckMin, ageCheckMax),
                            incomeCheck),
                        ratioCheck),
                    nameCheck);


            Expression<Func<bool>> finalExpression = Expression.Lambda<Func<bool>>(combined);
            
            Assert.That(finalExpression, "Комплексная проверка (ручная сборка)");
        }


        [TestMethod("Простое сравнение - успешное")]
        public void ExprTree_SimpleComparison_Success()
        {
            int x = 5;
            int y = 10;
            
            Assert.That(() => x > y);
        }


        [TestMethod("Комбинация с AND")]
        public void ExprTree_ComplexAnd_Failure()
        {
            int age = 16;
            decimal income = 60_000m;
            
            Assert.That(() => age >= 18 && income > 50_000m);
        }
    }
}
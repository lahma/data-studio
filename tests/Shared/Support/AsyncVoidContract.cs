using System.Reflection;
using System.Runtime.CompilerServices;

namespace DataStudio;

/// <summary>
/// AGENTS.md hard rule 6 for a module's compiled assemblies. An <c>async</c> lambda converted to an <c>Action</c>, one added to an event, and an <c>async</c> local
/// function returning <c>void</c> are each an <c>async void</c> with different spelling, which a source scan cannot see. The compiler turns every one of them, and a
/// declared <c>async void</c>, into a <c>void</c> method carrying <c>[AsyncStateMachine]</c> (closure classes included), so that is what is looked for.
/// </summary>
public abstract class AsyncVoidContract
{
    /// <summary>One type of each assembly the suite answers for.</summary>
    protected abstract Type[] OneTypeOfEachAssembly { get; }

    [Fact]
    public void No_compiled_method_is_an_async_void()
    {
        Assembly[] assemblies = [.. OneTypeOfEachAssembly.Select(static x => x.Assembly)];
        assemblies.Should().NotBeEmpty("scanning nothing would pass for the wrong reason").And.OnlyHaveUniqueItems("each line names another assembly");

        string[] offenders = [.. VoidAsyncMethods(assemblies.SelectMany(static x => x.GetTypes()))];

        offenders.Should().BeEmpty(
            "hard rule 6: a void-returning async method (an async lambda on an Action or an event handler, or an async void local function) is an async void "
            + "with different spelling, and its exception kills the circuit. Offenders: " + string.Join(", ", offenders));
    }

    /// <summary>The anti-vacuity check: the two async void shapes are found, a <c>Func&lt;Task&gt;</c> lambda and an async <c>Task</c> method are not.</summary>
    [Fact]
    public void The_scan_finds_an_async_lambda_on_an_Action_and_an_async_void_local_function_and_ignores_a_Func_of_Task()
    {
        string[] flagged = [.. VoidAsyncMethods(typeof(AsyncVoidFixture).Assembly.GetTypes()
            .Where(static x => x == typeof(AsyncVoidFixture) || x.DeclaringType == typeof(AsyncVoidFixture)))];

        flagged.Should().HaveCount(2, "exactly the async lambda on an Action and the async void local function: " + string.Join(", ", flagged));
        flagged.Should().NotContain(static x => x.Contains("Fine", StringComparison.Ordinal));
    }

    private static IEnumerable<string> VoidAsyncMethods(IEnumerable<Type> types) =>
        IlCode.MethodsOf(types).OfType<MethodInfo>()
            .Where(static x => x.ReturnType == typeof(void) && x.GetCustomAttribute<AsyncStateMachineAttribute>() is not null)
            .Select(static x => x.DeclaringType!.FullName + "::" + x.Name);

    /// <summary>What the scan has to find (and not find). Never called.</summary>
    private static class AsyncVoidFixture
    {
        public static Action Lambda()
        {
            Action action = async () => await Task.Yield();
            return action;
        }

        public static void LocalFunction()
        {
            async void Run() => await Task.Yield();
            Run();
        }

        public static Func<Task> Fine()
        {
            Func<Task> func = async () => await Task.Yield();
            return func;
        }

        public static async Task FineToo() => await Task.Yield();
    }
}

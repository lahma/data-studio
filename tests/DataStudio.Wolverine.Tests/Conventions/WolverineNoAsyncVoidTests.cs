namespace DataStudio.Wolverine.Tests.Conventions;

/// <summary>AGENTS.md hard rule 6 for the Wolverine module.</summary>
public class WolverineNoAsyncVoidTests : AsyncVoidContract
{
    protected override Type[] OneTypeOfEachAssembly => [typeof(WolverineModuleOptions)];
}

namespace DataStudio.Firebird.Tests.Conventions;

/// <summary>AGENTS.md hard rule 6 for the Firebird module.</summary>
public class FirebirdNoAsyncVoidTests : AsyncVoidContract
{
    protected override Type[] OneTypeOfEachAssembly => [typeof(FirebirdOptions)];
}

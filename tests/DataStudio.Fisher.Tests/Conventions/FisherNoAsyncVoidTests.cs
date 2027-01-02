namespace DataStudio.Fisher.Tests.Conventions;

/// <summary>AGENTS.md hard rule 6 for the Fisher module.</summary>
public class FisherNoAsyncVoidTests : AsyncVoidContract
{
    protected override Type[] OneTypeOfEachAssembly => [typeof(FisherOptions)];
}

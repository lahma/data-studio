namespace DataStudio.Sqlite.Tests.Conventions;

/// <summary>AGENTS.md hard rule 6 for the SQLite module.</summary>
public class SqliteNoAsyncVoidTests : AsyncVoidContract
{
    protected override Type[] OneTypeOfEachAssembly => [typeof(SqliteOptions)];
}

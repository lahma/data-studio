namespace DataStudio.Kafka.Tests.Conventions;

/// <summary>AGENTS.md hard rule 6 for the Kafka engine, its two drivers (Confluent's hosts the librdkafka handlers) and the module.</summary>
public class KafkaNoAsyncVoidTests : AsyncVoidContract
{
    protected override Type[] OneTypeOfEachAssembly => [typeof(KafkaEngineOptions), typeof(KafkaConfluentExtensions), typeof(KafkaDekafExtensions), typeof(KafkaOptions)];
}

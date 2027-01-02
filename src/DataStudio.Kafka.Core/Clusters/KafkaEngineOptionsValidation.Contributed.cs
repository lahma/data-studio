using DataStudio.Kafka.Core.Drivers;

namespace DataStudio.Kafka.Core.Clusters;

/// <summary>
/// The rules a cluster a source contributed must meet (decision 5.2): the host's own, applied to the pieces a source gives. A cluster that
/// fails one is skipped and noted by the registry, never thrown, because one bad discovery must not take down the host's own clusters.
/// </summary>
internal static partial class KafkaEngineOptionsValidation
{
    /// <summary>The most characters of a discovered topic's description.</summary>
    internal const int MaxDiscoveredDescriptionLength = 500;

    /// <summary>The problems with <paramref name="cluster" />; empty when there are none.</summary>
    /// <param name="cluster">The contributed cluster.</param>
    /// <param name="driver">The driver, which may refuse a connection it cannot use.</param>
    public static IReadOnlyList<string> ValidateContributed(KafkaContributedCluster cluster, IKafkaDriver? driver)
    {
        ArgumentNullException.ThrowIfNull(cluster);

        List<string> problems = [];
        string label = "Cluster '" + Display(cluster.Key) + "'";

        if (!KafkaClusterKey.IsValid(cluster.Key))
        {
            problems.Add(KafkaEngineText.ClusterKeyInvalid(label));
        }

        if (cluster.TenantId is not null && !KafkaClusterKey.IsValidTenantId(cluster.TenantId))
        {
            problems.Add(KafkaEngineText.TenantIdInvalid(label, KafkaClusterKey.MaxTenantIdLength));
        }

        ValidateCluster(problems, driver, label, cluster.Connection, cluster.Builder);

        return problems;
    }
}

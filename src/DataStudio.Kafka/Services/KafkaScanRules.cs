using System.Globalization;

using DataStudio.Kafka.Core.Clusters;
using DataStudio.Kafka.Core.Decoding;
using DataStudio.Kafka.Core.Scanning;
using DataStudio.Services;

using Microsoft.Extensions.Logging;

namespace DataStudio.Kafka.Services;

/// <summary>
/// What the services that start a scan - the search, the related-records search and the live tail - have in common: the bound on the topics named, what a refusal or an end is audited as,
/// and the record of a search. Each service keeps its own gates in its own order (hard rule 5); the question they ask of the policies is <see cref="KafkaAuthorization.FirstRefusalAsync" />.
/// </summary>
internal static class KafkaScanRules
{
    /// <summary>The topics a visitor named, each once and in their order, or the sentence of what is wrong with them.</summary>
    /// <param name="topics">The topics as they were sent.</param>
    /// <param name="names">The topics' names; empty when there is a problem.</param>
    public static string? TopicsProblem(IReadOnlyList<string> topics, out KafkaTopicName[] names)
    {
        names = [];

        if (topics.Count is < 1 or > KafkaText.MaxSearchTopics)
        {
            return KafkaText.SearchTopicCount;
        }

        List<KafkaTopicName> parsed = [];
        foreach (string topic in topics)
        {
            if (!KafkaTopicName.TryCreate(topic, out KafkaTopicName name))
            {
                return KafkaText.SearchTopicInvalid;
            }

            if (!parsed.Contains(name))
            {
                parsed.Add(name);
            }
        }

        names = [.. parsed];
        return null;
    }

    /// <summary>What the engine's refusal to start is audited as. A process that is shutting down is a state, not a rule of the studio's: failed. The limiter and the budgets are the engine's rules: refused.</summary>
    /// <param name="refusal">The engine's refusal.</param>
    public static StudioActionOutcome OutcomeOf(KafkaScanRefusal refusal) =>
        refusal == KafkaScanRefusal.ShuttingDown ? StudioActionOutcome.Failed : StudioActionOutcome.Refused;

    /// <summary>What a scan that ended is audited as. The broker's own refusal of READ (NotAuthorized) is a scan that ran and failed: the studio's own guards answered before it started.</summary>
    /// <param name="reason">Why it ended.</param>
    public static StudioActionOutcome OutcomeOf(KafkaScanStopReason reason) =>
        reason is KafkaScanStopReason.Failed or KafkaScanStopReason.Unavailable or KafkaScanStopReason.NotAuthorized
            ? StudioActionOutcome.Failed
            : StudioActionOutcome.Succeeded;

    /// <summary>Records a search that ran, once, when it ended: the ring entry and event 9600, or 9601 when it ended without a result. Needs nothing from a scope that may be disposing.</summary>
    /// <param name="actionLog">The audit.</param>
    /// <param name="logger">The service's own logger.</param>
    /// <param name="search">What was searched.</param>
    /// <param name="plan">The plan that ran.</param>
    /// <param name="user">Who searched.</param>
    /// <param name="result">The engine's result, or <see langword="null" /> when there is none.</param>
    public static void RecordSearch(KafkaActionLog actionLog, ILogger logger, KafkaRecordedSearch search, KafkaScanPlan plan, string user, KafkaScanResult? result)
    {
        string topics = string.Join(", ", search.Topics);

        if (result is null)
        {
            const string Reason = "The search ended without a result.";
            actionLog.Record(search.Cluster, search.Topics, search.Action, search.Target, StudioActionOutcome.Failed, Reason, KafkaCapability.SearchRecords);
            logger.SearchNotRun(user, topics, search.LoggedCluster, search.Cluster.TenantId, Reason, plan.AuditText);
            return;
        }

        bool readValues = plan.ReadsValues && plan.Request.Grant.HasFlag(KafkaReadGrant.Payload);
        string message = string.Create(
            CultureInfo.InvariantCulture,
            $"{KafkaDisplay.Count(result.Records, "record")} and {KafkaDisplay.Bytes(result.Bytes)} read; stopped by {result.StopReason}{result.PruningAuditText}{result.IndexAuditText}; predicate: {plan.AuditText}{(readValues ? "; values read" : string.Empty)}");

        actionLog.Record(search.Cluster, search.Topics, search.Action, search.Target, OutcomeOf(result.StopReason), message, readValues ? KafkaCapability.ReadPayloads : KafkaCapability.SearchRecords);
        logger.SearchRan(
            user,
            topics,
            search.LoggedCluster,
            search.Cluster.TenantId,
            search.From,
            search.To,
            result.Records,
            result.Bytes,
            result.StopReason.ToString(),
            plan.AuditText);
    }
}

/// <summary>A search as <see cref="KafkaScanRules.RecordSearch" /> records it.</summary>
/// <param name="Cluster">The cluster entry.</param>
/// <param name="LoggedCluster">The cluster as events 9600 and 9601 name it.</param>
/// <param name="Topics">The topics, as they were asked for.</param>
/// <param name="From">The window's start (UTC).</param>
/// <param name="To">The window's end (UTC).</param>
/// <param name="Action">The ring entry's action.</param>
/// <param name="Target">The ring entry's target.</param>
internal sealed record KafkaRecordedSearch(
    KafkaClusterEntry Cluster, string LoggedCluster, IReadOnlyList<string> Topics, DateTimeOffset From, DateTimeOffset To, string Action, string Target);

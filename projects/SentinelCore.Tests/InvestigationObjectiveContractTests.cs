// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         InvestigationObjectiveContractTests.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;

using SentinelCore.Contracts.Contracts;
using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.Orchestrations.Workflows.Executors;




namespace SentinelCore.Tests;





/// <summary>
///     Pins the <see cref="InvestigationObjective" /> wire contract and the property that it is a pure
///     transport DTO.
/// </summary>
/// <remarks>
///     The required-field guard used to be <c>[JsonRequired]</c>, which turned a content problem into a
///     deserialization exception inside the workflow. Required-field enforcement now belongs to the
///     classification service, so this test carries the drift guard the attribute used to provide.
/// </remarks>
[TestClass]
public sealed class InvestigationObjectiveContractTests
{
    /// <summary>
    ///     The wire names the classifier emits and every downstream reader depends on.
    /// </summary>
    private static readonly string[] ExpectedWireNames = ["originalSignal", "signalSummary", "source", "sourceType", "severity", "investigationQuestions"];

    /// <summary>
    ///     The four fields the classification service requires before it accepts an objective.
    /// </summary>
    private static readonly string[] RequiredFields = ["originalSignal", "signalSummary", "source", "sourceType"];








    /// <summary>
    ///     A fully populated objective must round-trip without losing or renaming a field.
    /// </summary>
    [TestMethod]
    public void InvestigationObjective_RoundTripsUnderPinnedWireNames()
    {
        // Arrange
        InvestigationObjective original = new()
        {
            OriginalSignal = "Event 4 logged a size warning.",
            SignalSummary = "The PerfDiag logger reached its size cap.",
            Source = "Microsoft-Windows-Kernel-EventTracing",
            SourceType = "event log",
            Severity = "low",
            InvestigationQuestions = ["Should the cap be raised?"]
        };

        // Act — serialize with the same options the agent pipeline uses, so the pinned names are the
        // names that actually travel on the wire.
        string json = JsonSerializer.Serialize(original, AIJsonUtilities.DefaultOptions);
        using JsonDocument document = JsonDocument.Parse(json);
        InvestigationObjective? roundTripped = JsonSerializer.Deserialize<InvestigationObjective>(json, AIJsonUtilities.DefaultOptions);

        // Assert
        string[] actualNames = document.RootElement.EnumerateObject().Select(property => property.Name).ToArray();
        CollectionAssert.AreEquivalent(ExpectedWireNames, actualNames, "The objective's wire names are a stable contract.");

        Assert.IsNotNull(roundTripped, "A serialized objective must deserialize back into an objective.");
        Assert.AreEqual(original.OriginalSignal, roundTripped.OriginalSignal);
        Assert.AreEqual(original.SignalSummary, roundTripped.SignalSummary);
        Assert.AreEqual(original.Source, roundTripped.Source);
        Assert.AreEqual(original.SourceType, roundTripped.SourceType);
        Assert.AreEqual(original.Severity, roundTripped.Severity);
        CollectionAssert.AreEqual(original.InvestigationQuestions.ToArray(), roundTripped.InvestigationQuestions.ToArray());
    }








    /// <summary>
    ///     The four required fields must be non-nullable strings, which is what places them in the generated
    ///     schema's required set.
    /// </summary>
    [TestMethod]
    public void InvestigationObjective_RequiredFieldsAreNonNullableStrings()
    {
        // Act
        PropertyInfo[] required = typeof(InvestigationObjective).GetProperties()
                .Where(property => RequiredFields.Contains(GetWireName(property), StringComparer.Ordinal))
                .ToArray();

        // Assert
        Assert.HasCount(RequiredFields.Length, required, "Every required wire name must map to exactly one property.");

        foreach (PropertyInfo property in required)
        {
            Assert.AreEqual(typeof(string), property.PropertyType, $"'{property.Name}' must be a non-nullable string.");
        }
    }








    /// <summary>
    ///     The DTO must carry no persistence and no JSON serialization attributes.
    /// </summary>
    [TestMethod]
    public void InvestigationObjective_CarriesNoPersistenceOrJsonAttributes()
    {
        // Arrange
        PropertyInfo[] properties = typeof(InvestigationObjective).GetProperties();

        // Act + Assert
        Assert.IsEmpty(
                typeof(InvestigationObjective).GetCustomAttributes(inherit: false).Where(attribute => IsPersistenceOrJson((Attribute)attribute)),
                "The DTO type must not carry persistence or JSON attributes.");

        foreach (PropertyInfo property in properties)
        {
            Attribute[] offending = property.GetCustomAttributes(inherit: false).OfType<Attribute>().Where(IsPersistenceOrJson).ToArray();

            Assert.IsEmpty(offending, $"'{property.Name}' must not carry persistence or JSON attributes: {string.Join(", ", offending.Select(attribute => attribute.GetType().Name))}.");
        }
    }








    /// <summary>
    ///     The DTO must not model case identity or lifecycle timestamps: those belong to the Case Flow Engine.
    /// </summary>
    [TestMethod]
    public void InvestigationObjective_ModelsNoPersistenceOwnedState()
    {
        // Arrange
        string[] propertyNames = typeof(InvestigationObjective).GetProperties().Select(property => property.Name).ToArray();

        // Act + Assert
        CollectionAssert.DoesNotContain(propertyNames, "Id", "Case identity is owned by the Case Flow Engine, not the objective.");
        CollectionAssert.DoesNotContain(propertyNames, "TimeStamp", "Signal timestamps are owned by the Case Flow Engine, not the objective.");
    }








    /// <summary>
    ///     The classification outcome must be incapable of carrying operator text, so prose can never be read
    ///     as an objective downstream.
    /// </summary>
    [TestMethod]
    public void ClassificationOutcome_CannotCarryChatMessageText()
    {
        // Arrange
        Type[] outcomeTypes = typeof(ClassificationOutcome).GetNestedTypes(BindingFlags.Public);

        // Act + Assert
        Assert.IsNotEmpty(outcomeTypes, "The outcome hierarchy must declare its cases.");

        foreach (Type outcome in outcomeTypes)
        {
            foreach (PropertyInfo property in outcome.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                Assert.AreNotEqual(
                        typeof(ChatMessage),
                        property.PropertyType,
                        $"'{outcome.Name}.{property.Name}' must not carry a ChatMessage: a classification result is an objective or a reason, never text.");
            }
        }
    }








    /// <summary>
    ///     The classifier executable must accept the typed handoff, so an operator status line cannot be
    ///     dispatched to it as a classification job.
    /// </summary>
    [TestMethod]
    public void SignalClassifierExecutor_AcceptsTypedClassificationRequest()
    {
        // Act
        MethodInfo[] handlers = typeof(SignalClassifierExecutor)
                .GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(method => method.GetCustomAttribute<MessageHandlerAttribute>() is not null)
                .ToArray();

        // Assert
        Assert.IsNotEmpty(handlers, "The classifier must declare at least one message handler.");
        Assert.IsTrue(
                handlers.Any(handler => handler.GetParameters().Length > 0 && handler.GetParameters()[0].ParameterType == typeof(ClassificationRequest)),
                "The classifier must accept the typed classification handoff.");
        Assert.IsFalse(
                handlers.Any(handler => handler.GetParameters().Length > 0 && handler.GetParameters()[0].ParameterType == typeof(ChatMessage)),
                "The classifier must not accept a bare message: any text would then be dispatchable as work.");
    }








    /// <summary>
    ///     Gets the JSON wire name for a property, honouring an override when one is (re)introduced.
    /// </summary>
    /// <param name="property">The property to inspect.</param>
    /// <returns>The wire name the serializer uses.</returns>
    private static string GetWireName(PropertyInfo property)
    {
        JsonPropertyNameAttribute? attribute = property.GetCustomAttribute<JsonPropertyNameAttribute>();

        return attribute?.Name ?? JsonNamingPolicy.CamelCase.ConvertName(property.Name);
    }








    /// <summary>
    ///     Decides whether an attribute is a persistence or JSON serialization concern.
    /// </summary>
    /// <param name="attribute">The attribute to test.</param>
    /// <returns><see langword="true" /> when the attribute belongs to persistence or JSON serialization.</returns>
    private static bool IsPersistenceOrJson(Attribute attribute)
    {
        return attribute is JsonPropertyNameAttribute
                or JsonRequiredAttribute
                or JsonIgnoreAttribute
                or System.Text.Json.Serialization.JsonConverterAttribute
                or DatabaseGeneratedAttribute
                or TableAttribute
                or KeyAttribute
                or ColumnAttribute;
    }




}

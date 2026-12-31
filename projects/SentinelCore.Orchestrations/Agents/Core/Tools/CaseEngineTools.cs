// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         CaseEngineTools.cs
// Author: Kyle L. Crowder
// Build Num:  121706



#pragma warning disable MEAI001 // Experimental API


using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

using SentinelCore.CaseFlowEngine.Contracts;
using SentinelCore.CaseFlowEngine.Lifecycle;
using SentinelCore.Contracts.CaseFlow;




namespace SentinelCore.Orchestrations.Agents.Core.Tools;





/// <summary>
///     In-App CaseEngine tools for agents
/// </summary>
public class CaseEngineTools


{

    private readonly ICaseFile _caseFile;
    private readonly ICaseFlowEngine _engine;








    /// <summary>
    ///     Initializes a new instance of the <see cref="CaseEngineTools" /> class.
    /// </summary>
    /// <param name="engine">The engine that owns case creation and lifecycle.</param>
    /// <param name="caseFile">The case file that owns the case's report.</param>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="engine" /> or <paramref name="caseFile" /> is <see langword="null" />.
    /// </exception>
    public CaseEngineTools(ICaseFlowEngine engine, ICaseFile caseFile)
    {
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        _caseFile = caseFile ?? throw new ArgumentNullException(nameof(caseFile));
    }








    /// <summary>
    ///     Creates a new investigative case for the Sentinel Core platform.
    /// </summary>
    /// <param name="signal">The description of the signal in natural language.</param>
    /// <returns>A result whose message is the new case id, or a failure result.</returns>
    [Description("This is an AITool for creating new investigative cases for the Sentinel Core platform.")]
    [AIFunctionName("sc_internal_create_case")]
    [Experimental("MEAI001")]
    public async Task<ToolResult> CreateCaseAsync([Description("The description of the signal in natural language.")] string signal)
    {
        //Define the signal and tag the source of the case creation as 'Agent Tool'.
        Signal rawSignal = new(signal, "AgentTool");

        try
        {
            int caseId = await _engine.CreateCaseAsync(rawSignal);


            return ToolResult.Ok(caseId.ToString());
        }
        catch (Exception e)
        {
            return ToolResult.Fail($"Failed to create case. Exception: {e.Message}");
        }


    }








    /// <summary>
    ///     Inserts the final investigation report for a case into the database.
    /// </summary>
    /// <param name="caseID">The numeric case id to insert into, as returned by <see cref="CreateCaseAsync" />.</param>
    /// <param name="finalReport">The final investigation report text.</param>
    /// <returns>A result describing the outcome of the insert.</returns>
    [Description("Inserts the final investigation report for a case")]
    [AIFunctionName("sc_internal_insert_report")]
    public async Task<ToolResult> InsertReport([Description("The numeric case id to insert into, as returned by CreateCase")] string caseID, [Description("The final investigation report text")] string finalReport)
    {
        // A malformed id is a recoverable tool failure, not an exception that fails the agent's turn.
        if (!TryValidateCaseId(caseID, out string failureDetails))
        {
            return ToolResult.Fail(failureDetails);
        }

        int caseId = int.Parse(caseID.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture);

        try
        {
            int stored = await _caseFile.RecordReportAsync(caseId, finalReport).ConfigureAwait(false);

            return ToolResult.Ok($"Stored {stored} characters of report for case {caseId}.");
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return ToolResult.Fail($"The report was not stored for case {caseId}: {ex.Message}");
        }
    }








    /// <summary>
    ///     Validates a caller-supplied case id against the platform's case identity: the numeric id
    ///     returned by <see cref="CreateCase" />. A malformed id becomes a recoverable tool failure
    ///     instead of an exception that fails the calling agent's turn.
    /// </summary>
    /// <param name="caseID">The caller-supplied case id.</param>
    /// <param name="failureDetails">When validation fails, the guidance returned to the caller; otherwise empty.</param>
    /// <returns><see langword="true" /> when the id is a positive integer; otherwise <see langword="false" />.</returns>
    private static bool TryValidateCaseId(string? caseID, out string failureDetails)
    {
        if (int.TryParse(caseID?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int caseId) && caseId > 0)
        {
            failureDetails = string.Empty;
            return true;
        }

        failureDetails = $"'{caseID}' is not a valid case id. The case id must be the numeric id returned by CreateCase (for example '12').";
        return false;
    }







    /// <summary>
    ///     Carries the summaries extracted from an investigation report so that an agent can pass them to
    ///     <see cref="InsertPatternSummaries" />.
    /// </summary>
    public class ReportInfoDto
    {
        /// <summary>
        ///     Gets or sets the conclusion summary of the investigation.
        /// </summary>
        public string ConclusionSummary { get; set; } = string.Empty;

        /// <summary>
        ///     Gets or sets the findings summary of the investigation.
        /// </summary>
        public string FindingsSummary { get; set; } = string.Empty;

        /// <summary>
        ///     Gets or sets the hypothesis the investigation confirmed or rejected.
        /// </summary>
        public string Hypothesis { get; set; } = string.Empty;
    }
}

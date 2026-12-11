// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         MsLearnMcpTools.cs
// Author: Kyle L. Crowder
// Build Num:  121017



using System.ComponentModel;
using System.Net.Http.Json;




namespace SentinelCore.Orchestrations.Agents.Core.Tools;





/// <summary>
///     Temporary in-process tools for Microsoft Learn documentation search and retrieval over the Microsoft Learn
///     MCP endpoint. Registered as the <c>sc_knowledge_</c> tool group.
/// </summary>
/// <remarks>
/// </remarks>
public sealed class MsLearnMcpTools
{

    private readonly string _endpoint;

    /// <summary>
    ///     The default public Microsoft Learn MCP endpoint.
    /// </summary>
    public const string DefaultEndpoint = "https://learn.microsoft.com/api/mcp";

    /// <summary>
    ///     The environment variable that overrides the Microsoft Learn MCP endpoint.
    /// </summary>
    public const string EndpointEnvironmentVariable = "MSLEARN_MCP_ENDPOINT";

    private static readonly HttpClient HttpClient = new();








    /// <summary>
    ///     Initializes a new instance of the <see cref="MsLearnMcpTools" /> class.
    /// </summary>
    /// <param name="endpoint">
    ///     The Microsoft Learn MCP endpoint to call. When <c>null</c> or whitespace, the value of the
    ///     <see cref="EndpointEnvironmentVariable" /> environment variable is used when it is set to a non-empty
    ///     value, and <see cref="DefaultEndpoint" /> is used otherwise.
    /// </param>
    public MsLearnMcpTools(string? endpoint = null)
    {
        _endpoint = ResolveEndpoint(endpoint);
    }








    /// <summary>
    ///     Sends a JSON-RPC payload to the configured Microsoft Learn MCP endpoint and processes the response.
    /// </summary>
    /// <param name="payload">The JSON-RPC request payload to be sent to the endpoint.</param>
    /// <returns>
    ///     A <see cref="ToolResult" /> indicating the outcome of the operation.
    ///     On success, the result contains the raw response body from the endpoint.
    ///     On failure, it provides error details describing the issue.
    /// </returns>
    /// <remarks>
    ///     This method handles endpoint validation, payload validation, and error handling for the HTTP request.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    ///     Thrown if the endpoint is not configured or the payload is null.
    /// </exception>
    private async Task<ToolResult> CallLearnEndpoint(object payload)
    {
        if (string.IsNullOrEmpty(_endpoint))
        {
            return ToolResult.Fail("The endpoint is not configured.");
        }

        if (payload == null)
        {
            return ToolResult.Fail("The payload cannot be null.");
        }

        try
        {
            using HttpResponseMessage response = await HttpClient.PostAsync(_endpoint, JsonContent.Create(payload)).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return ToolResult.Fail($"The endpoint returned an error. Status code: {response.StatusCode}, Reason: {response.ReasonPhrase}");
            }

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            return ToolResult.Ok(json);
        }
        catch (Exception e)
        {
            return ToolResult.Fail($"The Microsoft Learn MCP endpoint call failed. Exception: {e}");
        }
    }








    /// <summary>
    ///     Fetches a Microsoft documentation page and converts it into markdown format.
    /// </summary>
    /// <param name="docUrl">
    ///     The URL of the documentation page to fetch. This must be a valid HTTP or HTTPS URL.
    /// </param>
    /// <returns>
    ///     A <see cref="ToolResult" /> object containing the raw MCP endpoint response body as the payload if the operation is
    ///     successful,
    ///     or a failure result with appropriate error details.
    /// </returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when the provided <paramref name="docUrl" /> is null, empty, or not a valid HTTP/HTTPS URL.
    /// </exception>
    /// <remarks>
    ///     This method interacts with the Microsoft Learn MCP endpoint to retrieve documentation content.
    ///     It validates the input URL and ensures it conforms to the expected format before making the request.
    /// </remarks>
    [Description("Fetch and convert a Microsoft documentation page into markdown format")]
    public async Task<ToolResult> FetchDocs([Description("The url of the doc you wish to fetch")] string docUrl)
    {
        if (string.IsNullOrWhiteSpace(docUrl))
        {
            return ToolResult.Fail("The provided URL is null or empty.", "Invalid Input");
        }

        if (!Uri.TryCreate(docUrl, UriKind.Absolute, out Uri? uriResult) || (uriResult.Scheme != Uri.UriSchemeHttp && uriResult.Scheme != Uri.UriSchemeHttps))
        {
            return ToolResult.Fail("The provided URL is not a valid HTTP or HTTPS URL.", "Invalid Input");
        }

        object payload = new { jsonrpc = "2.0", id = "docs-fetch", method = "tools/call", @params = new { name = "microsoft_docs_fetch", arguments = new { url = docUrl } } };
        try
        {
            return await CallLearnEndpoint(payload).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            return ToolResult.Fail($"An error occurred while calling the Learn endpoint: {ex.Message}", "Endpoint Error");
        }
    }








    /// <summary>
    ///     Resolves the endpoint to call from the explicit argument, the environment variable, or the default.
    /// </summary>
    /// <param name="endpoint">
    ///     The explicitly supplied endpoint, or <c>null</c>. If <c>null</c> or whitespace, the method attempts to
    ///     retrieve the endpoint from the <see cref="MsLearnMcpTools.EndpointEnvironmentVariable" /> environment variable.
    ///     If the environment variable is not set or is empty, the method defaults to
    ///     <see cref="MsLearnMcpTools.DefaultEndpoint" />.
    /// </param>
    /// <returns>
    ///     The resolved endpoint to call, either the explicitly supplied endpoint, the value from the environment variable,
    ///     or the default endpoint.
    /// </returns>
    private static string ResolveEndpoint(string? endpoint)
    {
        if (!string.IsNullOrWhiteSpace(endpoint))
        {
            return endpoint;
        }

        string? fromEnvironment = "https://learn.microsoft.com/api/mcp";

        return string.IsNullOrWhiteSpace(fromEnvironment) ? DefaultEndpoint : fromEnvironment;
    }








    /// <summary>
    ///     Searches for official Microsoft and Azure code snippets and examples.
    /// </summary>
    /// <param name="query">The search term to search for on Microsoft Learn documentation.</param>
    /// <param name="language">Optional programming language filter; may be <c>null</c>.</param>
    /// <returns>A result whose payload is the raw MCP endpoint response body, or a failure result.</returns>
    [Description("Search for official Microsoft/Azure code snippets and examples")]
    public async Task<ToolResult> SearchCodeSamples([Description("Search term to search for on MS Learn docs")] string query, [Description("Optional programming language filter")] string? language)
    {
        object payload = new { jsonrpc = "2.0", id = "code-search", method = "tools/call", @params = new { name = "microsoft_code_sample_search", arguments = new { query, language } } };

        return await CallLearnEndpoint(payload).ConfigureAwait(false);
    }








    /// <summary>
    ///     Performs semantic search against Microsoft official technical documentation.
    /// </summary>
    /// <param name="query">The search query for retrieval.</param>
    /// <returns>A result whose payload is the raw MCP endpoint response body, or a failure result.</returns>
    [Description("Performs semantic search against Microsoft official technical documentation")]
    public async Task<ToolResult> SearchDocs([Description("The search query for retrieval")] string query)
    {
        object payload = new { jsonrpc = "2.0", id = "docs-search", method = "tools/call", @params = new { name = "microsoft_docs_search", arguments = new { query } } };

        return await CallLearnEndpoint(payload).ConfigureAwait(false);
    }
}
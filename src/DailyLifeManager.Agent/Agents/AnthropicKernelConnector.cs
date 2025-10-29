using System.Text.Json;
using System.Text.Json.Nodes;
using Anthropic.SDK;
using Anthropic.SDK.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;

namespace DailyLifeManager.Agent.Agents;

/// <summary>
/// Custom connector that bridges Anthropic SDK with Semantic Kernel.
/// Converts Semantic Kernel plugins to Anthropic tool definitions and handles function execution.
/// </summary>
internal sealed class AnthropicKernelConnector
{
    private readonly ILogger<AnthropicKernelConnector> _logger;
    private readonly Kernel _kernel;
    private readonly AnthropicClient _anthropicClient;

    /// <summary>
    /// Initializes a new instance of the <see cref="AnthropicKernelConnector"/> class.
    /// </summary>
    /// <param name="logger">Logger instance.</param>
    /// <param name="kernel">Semantic Kernel instance with registered plugins.</param>
    /// <param name="anthropicClient">Anthropic client for Claude API.</param>
    public AnthropicKernelConnector(
        ILogger<AnthropicKernelConnector> logger,
        Kernel kernel,
        AnthropicClient anthropicClient)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _kernel = kernel ?? throw new ArgumentNullException(nameof(kernel));
        _anthropicClient = anthropicClient ?? throw new ArgumentNullException(nameof(anthropicClient));
    }

    /// <summary>
    /// Converts Semantic Kernel functions to Anthropic tool definitions.
    /// </summary>
    /// <returns>List of Anthropic tool definitions.</returns>
    public List<Anthropic.SDK.Common.Tool> GetAnthropicTools()
    {
        var tools = new List<Anthropic.SDK.Common.Tool>();

        foreach (var function in _kernel.Plugins.GetFunctionsMetadata())
        {
            try
            {
                // Build parameters schema as JsonNode
                var parametersDict = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["properties"] = function.Parameters.ToDictionary(
                        p => p.Name,
                        p => new Dictionary<string, object>
                        {
                            ["type"] = MapParameterType(p.ParameterType),
                            ["description"] = p.Description ?? p.Name
                        }
                    ),
                    ["required"] = function.Parameters
                        .Where(p => p.IsRequired)
                        .Select(p => p.Name)
                        .ToArray()
                };

                var parametersJson = JsonSerializer.Serialize(parametersDict);
                var parametersNode = JsonNode.Parse(parametersJson);

                // Use constructor to create Function (properties have init-only setters)
                var toolFunction = new Anthropic.SDK.Common.Function(
                    name: function.Name,
                    description: function.Description ?? function.Name,
                    parameters: parametersNode
                );

                // Use constructor to create Tool (properties have init-only setters)
                var tool = new Anthropic.SDK.Common.Tool(toolFunction);

                tools.Add(tool);

                _logger.LogDebug("Registered tool: {ToolName}", function.Name);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to convert function {FunctionName} to Anthropic tool", function.Name);
            }
        }

        _logger.LogInformation("Converted {Count} Semantic Kernel functions to Anthropic tools", tools.Count);
        return tools;
    }

    /// <summary>
    /// Executes a tool call using Semantic Kernel and returns the result.
    /// </summary>
    /// <param name="toolUse">Tool use request from Claude.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Tool result containing the function execution output.</returns>
    public async Task<ToolResultContent> ExecuteToolAsync(
        ToolUseContent toolUse,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Executing tool: {ToolName}", toolUse.Name);

            // Find the function in the kernel
            var function = _kernel.Plugins.GetFunctionsMetadata()
                .FirstOrDefault(f => f.Name == toolUse.Name);

            if (function == null)
            {
                _logger.LogWarning("Tool not found: {ToolName}", toolUse.Name);
                return CreateErrorToolResult(toolUse.Id, $"Tool '{toolUse.Name}' not found");
            }

            // Convert tool input to Semantic Kernel arguments
            var arguments = new KernelArguments();

            if (toolUse.Input is JsonNode jsonNode)
            {
                var jsonObject = jsonNode.AsObject();
                foreach (var property in jsonObject)
                {
                    arguments[property.Key] = ConvertJsonNodeValue(property.Value);
                }
            }

            // Execute the function
            var kernelFunction = _kernel.Plugins.GetFunction(function.PluginName, function.Name);
            var result = await kernelFunction.InvokeAsync(_kernel, arguments, cancellationToken);

            var resultValue = result.GetValue<object>()?.ToString() ?? string.Empty;

            _logger.LogInformation("Tool {ToolName} executed successfully", toolUse.Name);

            return new ToolResultContent
            {
                ToolUseId = toolUse.Id,
                Content = new List<ContentBase> { new Anthropic.SDK.Messaging.TextContent { Text = resultValue } }
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing tool {ToolName}", toolUse.Name);
            return CreateErrorToolResult(toolUse.Id, $"Error executing tool: {ex.Message}");
        }
    }

    /// <summary>
    /// Maps .NET parameter types to JSON schema types.
    /// </summary>
    private static string MapParameterType(Type? type)
    {
        if (type == null)
            return "string";

        if (type == typeof(int) || type == typeof(long) || type == typeof(short) || type == typeof(byte))
            return "integer";

        if (type == typeof(double) || type == typeof(float) || type == typeof(decimal))
            return "number";

        if (type == typeof(bool))
            return "boolean";

        if (type.IsArray || (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>)))
            return "array";

        return "string";
    }

    /// <summary>
    /// Converts JsonNode to appropriate .NET type.
    /// </summary>
    private static object? ConvertJsonNodeValue(JsonNode? node)
    {
        if (node == null)
            return null;

        if (node is JsonValue jsonValue)
        {
            if (jsonValue.TryGetValue<string>(out var strValue))
                return strValue;
            if (jsonValue.TryGetValue<int>(out var intValue))
                return intValue;
            if (jsonValue.TryGetValue<double>(out var doubleValue))
                return doubleValue;
            if (jsonValue.TryGetValue<bool>(out var boolValue))
                return boolValue;

            return jsonValue.ToString();
        }

        if (node is JsonArray jsonArray)
        {
            return jsonArray.Select(ConvertJsonNodeValue).ToList();
        }

        // JsonObject or other types - return as string
        return node.ToString();
    }

    /// <summary>
    /// Creates an error tool result.
    /// </summary>
    private static ToolResultContent CreateErrorToolResult(string toolUseId, string errorMessage)
    {
        var errorJson = JsonSerializer.Serialize(new
        {
            success = false,
            error = errorMessage,
            timestamp = DateTime.UtcNow
        });

        return new ToolResultContent
        {
            ToolUseId = toolUseId,
            Content = new List<ContentBase> { new Anthropic.SDK.Messaging.TextContent { Text = errorJson } },
            IsError = true
        };
    }
}

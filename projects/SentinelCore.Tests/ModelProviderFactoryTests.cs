// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         ModelProviderFactoryTests.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;

using SentinelCore.Contracts.Contracts;
using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.Orchestrations.Infrastructure.Providers;





namespace SentinelCore.Tests;





/// <summary>
///     Verifies the provider authority's two capabilities and its capability matrix.
/// </summary>
/// <remarks>
///     Client construction performs no network I/O, so a live <see cref="ModelProviderFactory" /> is the
///     system under test on every path. The capability matrix is a contract: a provider either produces
///     embeddings or refuses at build time with the capability named — never a runtime surprise at first
///     vector, and never a silent default.
/// </remarks>
[TestClass]
public sealed class ModelProviderFactoryTests
{
    private static ModelProviderFactory Factory() => new(NullLoggerFactory.Instance);





    /// <summary>
    ///     An Ollama chat card builds a chat client.
    /// </summary>
    [TestMethod]
    public void CreateChatClient_Ollama_ReturnsClient()
    {
        // Arrange
        ModelProviderFactory factory = Factory();
        ModelProfile card = TestModelCards.OllamaCard("beam:cloud");

        // Act
        IChatClient client = factory.CreateChatClient(card);

        // Assert
        Assert.IsNotNull(client, "A complete Ollama chat card must build a chat client.");
    }





    /// <summary>
    ///     An OpenAI card without an API key is refused at build time rather than at first request.
    /// </summary>
    [TestMethod]
    public void CreateChatClient_OpenAIWithoutApiKey_Throws()
    {
        // Arrange
        ModelProviderFactory factory = Factory();
        ModelProfile card = new(endpoint: "https://api.openai.com/v1", modelId: "gpt-test", temperature: 0.1f, provider: ModelProfile.ModelProvider.OpenAI);

        // Act
        void Act() => factory.CreateChatClient(card);

        // Assert
        Assert.ThrowsExactly<ArgumentException>(Act, "An OpenAI card without a key must be refused when it is built.");
    }





    /// <summary>
    ///     An Ollama embedding card builds a generator that carries the embedding capability.
    /// </summary>
    [TestMethod]
    public void CreateEmbeddingGenerator_Ollama_ReturnsGenerator()
    {
        // Arrange
        ModelProviderFactory factory = Factory();
        ModelProfile card = TestModelCards.OllamaCard("mxbai-embed-large:latest");

        // Act
        IEmbeddingGenerator<string, Embedding<float>> generator = factory.CreateEmbeddingGenerator(card);

        // Assert
        Assert.IsNotNull(generator, "A complete Ollama embedding card must build a generator.");
    }





    /// <summary>
    ///     An unnamed embedding card is an unconfigured card: the factory refuses instead of falling back.
    /// </summary>
    [TestMethod]
    public void CreateEmbeddingGenerator_OllamaWithoutModelId_Throws()
    {
        // Arrange
        ModelProviderFactory factory = Factory();
        ModelProfile card = new(endpoint: "http://127.0.0.1:11434", modelId: "", temperature: 0.1f, provider: ModelProfile.ModelProvider.Ollama);

        // Act
        void Act() => _ = factory.CreateEmbeddingGenerator(card);

        // Assert
        Assert.ThrowsExactly<ArgumentException>(Act, "An embedding card with no model id is a gate condition, not a default.");
    }





    /// <summary>
    ///     OpenAI-compatible providers resolve through the embedding adapter.
    /// </summary>
    [TestMethod]
    public void CreateEmbeddingGenerator_OpenAICompatibleCards_ReturnGenerators()
    {
        // Arrange
        ModelProviderFactory factory = Factory();

        ModelProfile openAi = new(endpoint: "https://api.openai.com/v1", modelId: "text-embedding-test", temperature: 0.1f, provider: ModelProfile.ModelProvider.OpenAI, apiKey: "sk-test");
        ModelProfile github = new(endpoint: "https://models.inference.ai.azure.com", modelId: "embedding-test", temperature: 0.1f, provider: ModelProfile.ModelProvider.GitHubModels, apiKey: "gh-token");
        ModelProfile foundry = new(endpoint: "https://resource.services.ai.azure.com/openai/v1", modelId: "embedding-test", temperature: 0.1f, provider: ModelProfile.ModelProvider.Foundry, apiKey: "foundry-key");
        ModelProfile azureOpenAi = new(endpoint: "https://resource.openai.azure.com", modelId: "embedding-deployment", temperature: 0.1f, provider: ModelProfile.ModelProvider.AzureOpenAI, apiKey: "azure-key");

        // Act
        IEmbeddingGenerator<string, Embedding<float>> openAiGenerator = factory.CreateEmbeddingGenerator(openAi);
        IEmbeddingGenerator<string, Embedding<float>> githubGenerator = factory.CreateEmbeddingGenerator(github);
        IEmbeddingGenerator<string, Embedding<float>> foundryGenerator = factory.CreateEmbeddingGenerator(foundry);
        IEmbeddingGenerator<string, Embedding<float>> azureOpenAiGenerator = factory.CreateEmbeddingGenerator(azureOpenAi);

        // Assert
        Assert.IsNotNull(openAiGenerator, "An OpenAI card must build a generator.");
        Assert.IsNotNull(githubGenerator, "A GitHub Models card must build a generator.");
        Assert.IsNotNull(foundryGenerator, "A Foundry card must build a generator.");
        Assert.IsNotNull(azureOpenAiGenerator, "An Azure OpenAI card must build a generator.");
    }





    /// <summary>
    ///     Anthropic offers no embedding endpoint; the capability matrix must refuse at build time.
    /// </summary>
    [TestMethod]
    public void CreateEmbeddingGenerator_Anthropic_ThrowsCapabilityException()
    {
        // Arrange
        ModelProviderFactory factory = Factory();
        ModelProfile card = new(endpoint: "https://api.anthropic.com", modelId: "claude-test", temperature: 0.1f, provider: ModelProfile.ModelProvider.Anthropic, apiKey: "anthropic-key");

        // Act
        void Act() => _ = factory.CreateEmbeddingGenerator(card);

        // Assert
        NotSupportedException rejection = Assert.ThrowsExactly<NotSupportedException>(Act, "An Anthropic embedding card must be refused when it is built, not at first vector.");
        StringAssert.Contains(rejection.Message, "embedding", "The refusal must name the missing capability.");
    }





    /// <summary>
    ///     The ONNX Runtime path is chat-only; the matrix must refuse an embedding card.
    /// </summary>
    [TestMethod]
    public void CreateEmbeddingGenerator_OnnxRuntime_ThrowsCapabilityException()
    {
        // Arrange
        ModelProviderFactory factory = Factory();
        ModelProfile card = new(endpoint: "local", modelId: "onnx-embed", temperature: 0.1f, provider: ModelProfile.ModelProvider.OnnxRuntime, modelPath: "C:\\models\\embed");

        // Act
        void Act() => _ = factory.CreateEmbeddingGenerator(card);

        // Assert
        Assert.ThrowsExactly<NotSupportedException>(Act, "An ONNX embedding card must be refused at build time.");
    }





    /// <summary>
    ///     The Azure AI model-inference profile has no embedding capability; the matrix refuses it.
    /// </summary>
    [TestMethod]
    public void CreateEmbeddingGenerator_AzureInference_ThrowsCapabilityException()
    {
        // Arrange
        ModelProviderFactory factory = Factory();
        ModelProfile card = new(endpoint: "https://resource.services.ai.azure.com/models", modelId: "embed", temperature: 0.1f, provider: ModelProfile.ModelProvider.Azure, apiKey: "azure-key");

        // Act
        void Act() => _ = factory.CreateEmbeddingGenerator(card);

        // Assert
        NotSupportedException rejection = Assert.ThrowsExactly<NotSupportedException>(Act, "An Azure AI inference embedding card must be refused at build time.");
        StringAssert.Contains(rejection.Message, "embedding", "The refusal must name the missing capability.");
    }





    /// <summary>
    ///     A null card is a programming defect, refused immediately.
    /// </summary>
    [TestMethod]
    public void CreateEmbeddingGenerator_NullCard_Throws()
    {
        // Arrange
        ModelProviderFactory factory = Factory();

        // Act
        void Act() => factory.CreateEmbeddingGenerator(null!);

        // Assert
        Assert.ThrowsExactly<ArgumentNullException>(Act);
    }
}

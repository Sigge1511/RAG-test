namespace RAG_SSC.Server.Models;

/// <summary>A chunk that the answer was based on.</summary>
public record ChatSource(string DocumentTitle, string Excerpt, double SimilarityScore);

/// <summary>The answer to a question, with what happened on the way.</summary>
/// <param name="SearchQuery">The question as searched for, with references to the conversation filled in.</param>
/// <param name="GuardrailStatus">
/// "answered", "abstained" when the model found no support in the sources,
/// or "no_context" when the search found nothing and the model was not asked.
/// </param>
public record ChatAnswer(string Answer, IReadOnlyList<ChatSource> Sources, long LatencyMs, string GuardrailStatus, string SearchQuery);

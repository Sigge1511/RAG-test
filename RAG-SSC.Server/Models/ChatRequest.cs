using System.ComponentModel.DataAnnotations;

namespace RAG_SSC.Server.Models;

/// <summary>An earlier question in the conversation and the answer it got.</summary>
public record ChatTurn([Required] string Question, [Required] string Answer);

/// <summary>A question from the user, with the conversation before it.</summary>
public record ChatRequest([Required] string Question, IReadOnlyList<ChatTurn>? History = null);

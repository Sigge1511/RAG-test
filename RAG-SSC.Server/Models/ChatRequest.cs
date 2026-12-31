using System.ComponentModel.DataAnnotations;

namespace RAG_SSC.Server.Models;

/// <summary>A question from the user.</summary>
public record ChatRequest([Required] string Question);

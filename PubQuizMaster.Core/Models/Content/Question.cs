using System.Text.Json.Serialization;

namespace PubQuizMaster.Core.Models.Content;

public sealed class Question
{
    #region Public Properties

    public string Answer { get; set; } = string.Empty;

    public string AnswerDescription { get; set; } = string.Empty;

    public string Category { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public int Position { get; set; }

    /// <summary>
    /// Name of the Description field in the current export of the question editor.
    /// Write-only, so only the stored name Description is ever serialized.
    /// </summary>
    [JsonPropertyName("questionDescription")]
    public string? QuestionDescription
    {
        set => Description = value ?? string.Empty;
    }

    /// <summary>
    /// Name of the Text field in the current export of the question editor.
    /// Write-only, so only the stored name Text is ever serialized.
    /// </summary>
    [JsonPropertyName("question")]
    public string? QuestionText
    {
        set => Text = value ?? string.Empty;
    }

    public string Text { get; set; } = string.Empty;

    #endregion Public Properties
}

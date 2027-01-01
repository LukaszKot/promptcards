namespace PromptCards.Learning.Contracts;

public sealed record StudyPackPrompt(
    Guid PromptId, Guid CardId, int ContentVersion, StudyPackHtml Html, IReadOnlyList<StudyPackMedia> Media);

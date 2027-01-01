namespace PromptCards.Learning.Contracts;

public sealed record StudyPackDownload(IReadOnlyList<StudyPack> Packs, IReadOnlyList<StudyPackPrompt> Prompts);

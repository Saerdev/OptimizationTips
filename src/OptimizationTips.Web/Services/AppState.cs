using OptimizationTips.Runtime;

namespace OptimizationTips.Web.Services;

/// <summary>Per-tab state that outlives page navigation: language choice and unsaved code edits.</summary>
public sealed class AppState
{
    public string PreferredLanguage { get; set; } = Languages.CSharp;

    /// <summary>Edited code keyed by "lessonId/language/level".</summary>
    public Dictionary<string, string> Edits { get; } = [];

    /// <summary>Playground code keyed by language.</summary>
    public Dictionary<string, string> Drafts { get; } = [];
}

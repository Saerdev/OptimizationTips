using OptimizationTips.Runtime;

namespace OptimizationTips.Web.Services;

/// <summary>Where a lesson sits: a path (stage or track), a unit in it, and its position in the path.</summary>
public sealed record Placement(CurriculumPath Path, CurriculumUnit Unit, int UnitIndex, int Position);

/// <summary>A concept a lesson uses, and the earlier lesson that teaches it.</summary>
public sealed record Prerequisite(Concept Concept, LessonManifest Lesson, CurriculumPath Path);

/// <summary>A lesson elsewhere in the curriculum that shares a concept with this one.</summary>
public sealed record RelatedLesson(LessonManifest Lesson, CurriculumPath Path, Concept Concept);

/// <summary>
/// The curriculum with lessons and concepts resolved, and the questions the pages ask of it:
/// where a lesson sits, what comes next, what it builds on, and where else its ideas appear.
/// </summary>
public sealed class CurriculumMap
{
    readonly Dictionary<string, LessonManifest> lessons;
    readonly Dictionary<string, Concept> concepts;
    readonly Dictionary<string, List<Placement>> placements = [];

    public Curriculum Curriculum { get; }
    public IReadOnlyList<Concept> Concepts { get; }
    public IReadOnlyList<CurriculumPath> Stages => Curriculum.Stages;
    public IReadOnlyList<CurriculumPath> Tracks => Curriculum.Tracks;

    public CurriculumMap(Curriculum curriculum, IReadOnlyList<Concept> concepts, IReadOnlyList<LessonManifest> lessons)
    {
        Curriculum = curriculum;
        Concepts = concepts;
        this.lessons = lessons.ToDictionary(l => l.Id);
        this.concepts = concepts.ToDictionary(c => c.Id);

        foreach (var path in curriculum.AllPaths)
        {
            var position = 0;
            for (var u = 0; u < path.Units.Count; u++)
                foreach (var id in path.Units[u].Lessons)
                {
                    if (!placements.TryGetValue(id, out var list)) placements[id] = list = [];
                    list.Add(new Placement(path, path.Units[u], u, position++));
                }
        }
    }

    public LessonManifest? Lesson(string id) => lessons.GetValueOrDefault(id);
    public Concept? Concept(string id) => concepts.GetValueOrDefault(id);
    public CurriculumPath? Path(string id) => Curriculum.Find(id);
    public bool IsStage(CurriculumPath path) => Stages.Contains(path);

    /// <summary>The lessons of a path in teaching order (only those that exist).</summary>
    public List<LessonManifest> Sequence(CurriculumPath path) =>
        [.. path.LessonIds.Select(Lesson).OfType<LessonManifest>()];

    public IReadOnlyList<Placement> Placements(string id) => placements.GetValueOrDefault(id) ?? [];

    /// <summary>
    /// The placement to show for a lesson: in the requested path if it's there, else its foundations
    /// stage, else the first track that has it.
    /// </summary>
    public Placement? PlacementFor(string id, string? pathId)
    {
        var all = Placements(id);
        return all.FirstOrDefault(p => p.Path.Id == pathId)
            ?? all.FirstOrDefault(p => IsStage(p.Path))
            ?? all.FirstOrDefault();
    }

    /// <summary>What a learner on <paramref name="path"/> has been through, in order: the stages, then the track.</summary>
    List<string> Flow(CurriculumPath path) =>
        [.. Stages.SelectMany(s => s.LessonIds), .. IsStage(path) ? [] : path.LessonIds];

    /// <summary>
    /// For every concept the lesson uses: the first lesson before it on the learner's path that
    /// introduces it. Concepts taught only elsewhere show up in <see cref="Related"/> instead.
    /// </summary>
    public List<Prerequisite> Prerequisites(LessonManifest lesson, CurriculumPath path)
    {
        var flow = Flow(path);
        var here = flow.IndexOf(lesson.Id);
        if (here < 0) here = flow.Count;
        var result = new List<Prerequisite>();
        foreach (var conceptId in lesson.Uses.Except(lesson.Introduces))
        {
            if (Concept(conceptId) is not { } concept) continue;
            var teacher = flow.Take(here).Select(Lesson).OfType<LessonManifest>()
                .FirstOrDefault(l => l.Introduces.Contains(conceptId));
            if (teacher is not null && PlacementFor(teacher.Id, path.Id) is { } p)
                result.Add(new Prerequisite(concept, teacher, p.Path));
        }
        return result;
    }

    /// <summary>
    /// Lessons outside the learner's path where this lesson's ideas show up again: another lesson
    /// that teaches a concept this one uses or teaches, or one that applies what this one teaches.
    /// One entry per (concept, track), so a common idea doesn't fill the strip.
    /// </summary>
    public List<RelatedLesson> Related(LessonManifest lesson, CurriculumPath path, int max = 4)
    {
        var flow = Flow(path).ToHashSet();
        var mine = lesson.Introduces.Concat(lesson.Uses).ToList();
        var result = new List<RelatedLesson>();
        foreach (var other in lessons.Values.OrderBy(Order))
        {
            if (other.Id == lesson.Id || flow.Contains(other.Id)) continue;
            var shared = mine.FirstOrDefault(c => other.Introduces.Contains(c))
                ?? lesson.Introduces.FirstOrDefault(c => other.Uses.Contains(c));
            if (shared is null || Concept(shared) is not { } concept) continue;
            if (PlacementFor(other.Id, null) is { } p) result.Add(new RelatedLesson(other, p.Path, concept));
        }
        return [.. result
            .DistinctBy(r => (r.Concept.Id, r.Path.Id))
            .OrderBy(r => r.Lesson.Introduces.Contains(r.Concept.Id) ? 0 : 1)
            .Take(max)];
    }

    /// <summary>The next lesson on the path; at the end of a stage, the first lesson of the next stage.</summary>
    public (LessonManifest? Lesson, CurriculumPath? Path) Next(string id, CurriculumPath path)
    {
        var sequence = Sequence(path);
        var i = sequence.FindIndex(l => l.Id == id);
        if (i >= 0 && i + 1 < sequence.Count) return (sequence[i + 1], path);
        var stage = Stages.ToList().IndexOf(path);
        if (stage >= 0 && stage + 1 < Stages.Count && Sequence(Stages[stage + 1]) is [var first, ..])
            return (first, Stages[stage + 1]);
        return (null, null);
    }

    /// <summary>True for the last lesson of the last stage: where the learner picks a track.</summary>
    public bool IsBranchPoint(string id) =>
        Stages.Count > 0 && Sequence(Stages[^1]) is { Count: > 0 } last && last[^1].Id == id;

    public IEnumerable<LessonManifest> Introducing(string conceptId) =>
        lessons.Values.Where(l => l.Introduces.Contains(conceptId)).OrderBy(Order);

    public IEnumerable<LessonManifest> Using(string conceptId) =>
        lessons.Values.Where(l => l.Uses.Contains(conceptId) && !l.Introduces.Contains(conceptId)).OrderBy(Order);

    int Order(LessonManifest l) => PlacementFor(l.Id, null) is { } p
        ? Curriculum.AllPaths.ToList().IndexOf(p.Path) * 1000 + p.Position
        : int.MaxValue;
}

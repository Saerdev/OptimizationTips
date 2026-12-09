public static class Game
{
    public static SceneReport Run(SceneInput input)
    {
        var scene = Scene.Load(input.Nodes);
        var report = new SceneReport { Nodes = scene.Nodes.Count, Animated = input.Animations.Length };

        for (int frame = 0; frame < Harness.Frames; frame++)
        {
            // Animation: write this frame's pose into the animated nodes.
            foreach (var clip in input.Animations)
            {
                Harness.Pose(input.Nodes[clip.Node], clip, frame, out Vec2 position, out float rotation);
                var node = scene.Nodes[clip.Node];
                node.Position = position;
                node.Rotation = rotation;
            }

            scene.UpdateTransforms();

            if (frame % Harness.SampleEvery == Harness.SampleEvery - 1)
                report.Checksum += Checksum(scene);
        }
        return report;
    }

    static long Checksum(Scene scene)
    {
        long sum = 0;
        foreach (var node in scene.Nodes)
            sum += (long)MathF.Round(node.World.M31) + 7 * (long)MathF.Round(node.World.M32);
        return sum;
    }
}

public static class Game
{
    public static SceneReport Run(SceneInput input)
    {
        var scene = Scene.Load(input.Nodes);
        var report = new SceneReport { Nodes = scene.Count, Animated = input.Animations.Length };

        // Bind every clip to its node's slot once, at load time.
        var clipSlots = new int[input.Animations.Length];
        for (int c = 0; c < clipSlots.Length; c++)
            clipSlots[c] = scene.SlotOf(input.Animations[c].Node);

        for (int frame = 0; frame < Harness.Frames; frame++)
        {
            // Animation: write this frame's pose into the animated nodes.
            for (int c = 0; c < clipSlots.Length; c++)
            {
                var clip = input.Animations[c];
                Harness.Pose(input.Nodes[clip.Node], clip, frame, out Vec2 position, out float rotation);
                scene.SetPose(clipSlots[c], position, rotation);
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
        foreach (var world in scene.World)
            sum += (long)MathF.Round(world.M31) + 7 * (long)MathF.Round(world.M32);
        return sum;
    }
}

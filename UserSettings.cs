namespace _3D_project
{
    public class UserSettings
    {
        public int Seed { get; set; } = 12345;
        public float WalkSpeed { get; set; } = 15.5f;
        public float JumpForce { get; set; } = 11.3f;
        public int RenderDistance { get; set; } = 8;
        public float Fov { get; set; } = 60.0f;

        public bool Bunnyhop { get; set; } = false;
        public bool ContinuousBreaking { get; set; } = true;

        // Internal state
        public World.WorldGenType SelectedGen { get; set; } = World.WorldGenType.Overworld;
        public bool EnableCaching { get; set; } = true;
        public bool MultithreadedGen { get; set; } = true;
        public float HudScale { get; set; } = 3.0f;
    }
}

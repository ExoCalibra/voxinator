namespace _3D_project.World
{
    /// <summary>
    /// Generator that leaves all blocks as air. Used for the 3D Asset Editor workspace.
    /// </summary>
    public class EmptyGenerator : IWorldGenerator
    {
        public void Generate(Chunk chunk, Noise noise)
        {
            // Leave all blocks as default (air / ID 0)
        }
    }
}

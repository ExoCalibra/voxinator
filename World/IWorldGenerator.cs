namespace _3D_project.World
{
    public enum WorldGenType
    {
        Basic,
        Detailed,
        Overworld
    }

    public interface IWorldGenerator
    {
        void Generate(Chunk chunk, Noise noise);
    }
}

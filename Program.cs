using System;
using _3D_project.World;

namespace _3D_project
{
    public static class Program
    {
        private static void Main(string[] args)
        {
            int seed;
            if (args.Length > 0 && int.TryParse(args[0], out int parsedSeed))
            {
                seed = parsedSeed;
            }
            else
            {
                seed = new System.Random().Next();
            }

            int renderDistance = 8;
            if (args.Length > 1 && int.TryParse(args[1], out int parsedRD))
            {
                renderDistance = parsedRD;
            }

            IWorldGenerator generator = new OverworldGenerator();
            string genName = "Overworld";
            if (args.Length > 2)
            {
                if (args[2].ToLower() == "detailed")
                {
                    generator = new DetailedGenerator();
                    genName = "Detailed";
                }
                else if (args[2].ToLower() == "basic")
                {
                    generator = new BasicGenerator();
                    genName = "Basic";
                }
            }

            System.Console.WriteLine($"Using Seed: {seed}");
            System.Console.WriteLine($"Initial Render Distance: {renderDistance}");
            System.Console.WriteLine($"World Generation: {genName}");

            using (var game = new Game(1600, 1200, "3D Voxel Engine", seed, renderDistance, generator))
            {
                game.Run();
            }
        }
    }
}

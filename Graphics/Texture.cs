using System;
using OpenTK.Graphics.OpenGL4;

namespace _3D_project.Graphics
{
    public class Texture : IDisposable
    {
        public int Handle { get; private set; }

        public Texture()
        {
            Handle = GL.GenTexture();
            Bind();

            // Generate a 256x256 procedural atlas
            // 16x16 slots of 16x16 pixels
            int width = 256;
            int height = 256;
            byte[] data = GenerateAtlasData(width, height);

            GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgb, width, height, 0, PixelFormat.Rgb, PixelType.UnsignedByte, data);

            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);

            GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
        }

        private byte[] GenerateAtlasData(int width, int height)
        {
            byte[] pixels = new byte[width * height * 3];
            Random rnd = new Random();

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int blockX = x / 16;
                    int blockY = y / 16;
                    int index = (y * width + x) * 3;

                    // Block ID determined by (blockX, blockY)
                    // (0,0) = Grass, (1,0) = Dirt, (2,0) = Stone
                    if (blockY == 0)
                    {
                        if (blockX == 0) // Grass
                        {
                            float noise = (float)rnd.NextDouble();
                            pixels[index] = (byte)(30 + noise * 20);     // R
                            pixels[index + 1] = (byte)(150 + noise * 50); // G
                            pixels[index + 2] = (byte)(30 + noise * 20);  // B
                        }
                        else if (blockX == 1) // Dirt
                        {
                            float noise = (float)rnd.NextDouble();
                            pixels[index] = (byte)(80 + noise * 30);     // R
                            pixels[index + 1] = (byte)(50 + noise * 20);  // G
                            pixels[index + 2] = (byte)(30 + noise * 10);  // B
                        }
                        else if (blockX == 2) // Stone
                        {
                            float noise = (float)rnd.NextDouble();
                            pixels[index] = (byte)(100 + noise * 40);    // R
                            pixels[index + 1] = (byte)(100 + noise * 40); // G
                            pixels[index + 2] = (byte)(100 + noise * 40); // B
                        }
                        else // Default purple/magenta for empty slots
                        {
                            pixels[index] = 255; pixels[index + 1] = 0; pixels[index + 2] = 255;
                        }
                    }
                    else
                    {
                        pixels[index] = 255; pixels[index + 1] = 0; pixels[index + 2] = 255;
                    }
                }
            }

            return pixels;
        }

        public void Bind(TextureUnit unit = TextureUnit.Texture0)
        {
            GL.ActiveTexture(unit);
            GL.BindTexture(TextureTarget.Texture2D, Handle);
        }

        public void Dispose()
        {
            GL.DeleteTexture(Handle);
        }
    }
}

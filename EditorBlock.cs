using OpenTK.Mathematics;

namespace _3D_project
{
    public class EditorBlock
    {
        public Vector3 Position { get; set; }
        public Vector3 Rotation { get; set; } // Euler angles in degrees
        public Vector4 Color { get; set; } = new Vector4(0.8f, 0.8f, 0.8f, 1.0f);
        public float Metallic { get; set; } = 0.0f;
        public float Roughness { get; set; } = 0.5f;
        public int TypeID { get; set; } = 1;

        public EditorBlock(Vector3 position)
        {
            Position = position;
        }

        public Matrix4 GetModelMatrix()
        {
            return Matrix4.CreateRotationX(MathHelper.DegreesToRadians(Rotation.X)) *
                   Matrix4.CreateRotationY(MathHelper.DegreesToRadians(Rotation.Y)) *
                   Matrix4.CreateRotationZ(MathHelper.DegreesToRadians(Rotation.Z)) *
                   Matrix4.CreateTranslation(Position);
        }
    }
}

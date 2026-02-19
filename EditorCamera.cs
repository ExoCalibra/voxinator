using OpenTK.Mathematics;
using System;

namespace _3D_project
{
    /// <summary>
    /// Orbit camera for the 3D Asset Editor: rotate around target, pan, zoom, focus center.
    /// </summary>
    public class EditorCamera
    {
        private float _yaw = -MathHelper.PiOver2; // radians, around Y
        private float _pitch = MathHelper.DegreesToRadians(-30f);  // radians, looking from above
        private float _distance = 16f;
        private Vector3 _target = Vector3.Zero;

        private const float MinDistance = 2f;
        private const float MaxDistance = 128f;
        private const float MinPitch = -89f * MathF.PI / 180f;
        private const float MaxPitch = 89f * MathF.PI / 180f;
        private const float ZoomSpeed = 1.2f;
        private const float OrbitSpeed = 0.004f;
        private const float PanSpeed = 0.003f;

        public float AspectRatio { get; set; }
        public float Fov { get; set; } = MathHelper.DegreesToRadians(60f);

        public Vector3 Position => _target + GetOffset();
        public Vector3 Target => _target;
        public float Distance => _distance;

        private Vector3 GetOffset()
        {
            float x = MathF.Cos(_pitch) * MathF.Cos(_yaw);
            float y = MathF.Sin(_pitch);
            float z = MathF.Cos(_pitch) * MathF.Sin(_yaw);
            return -_distance * Vector3.Normalize(new Vector3(x, y, z));
        }

        public Matrix4 GetViewMatrix()
        {
            Vector3 pos = Position;
            Vector3 up = Vector3.UnitY;
            return Matrix4.LookAt(pos, _target, up);
        }

        public Matrix4 GetProjectionMatrix()
        {
            return Matrix4.CreatePerspectiveFieldOfView(Fov, AspectRatio, 0.1f, 500f);
        }

        /// <summary>Orbit: rotate around target (drag). Direction reversed so drag-left rotates view left.</summary>
        public void Orbit(float deltaYaw, float deltaPitch)
        {
            _yaw += deltaYaw * OrbitSpeed;
            _pitch -= deltaPitch * OrbitSpeed;
            _pitch = Math.Clamp(_pitch, MinPitch, MaxPitch);
        }

        /// <summary>Pan: move target (and thus view). Direction reversed so drag-left pans view left.</summary>
        public void Pan(float deltaRight, float deltaUp)
        {
            Vector3 offset = GetOffset();
            Vector3 forward = Vector3.Normalize(_target - (_target + offset));
            Vector3 right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, forward));
            Vector3 up = Vector3.Cross(forward, right);

            _target += right * (deltaRight * PanSpeed * _distance) + up * (deltaUp * PanSpeed * _distance);
        }

        /// <summary>Zoom: change distance to target. Positive = zoom out.</summary>
        public void Zoom(float delta)
        {
            _distance *= MathF.Pow(ZoomSpeed, -delta);
            _distance = Math.Clamp(_distance, MinDistance, MaxDistance);
        }

        /// <summary>Focus: set target to center (e.g. origin) and optionally reset distance.</summary>
        public void FocusCenter(float? resetDistance = 16f)
        {
            _target = Vector3.Zero;
            if (resetDistance.HasValue)
                _distance = Math.Clamp(resetDistance.Value, MinDistance, MaxDistance);
        }

        /// <summary>Set aspect ratio for projection.</summary>
        public void SetAspect(float width, float height)
        {
            if (height > 0) AspectRatio = width / height;
        }

        /// <summary>Get world-space ray from camera through viewport pixel (for picking/placement).</summary>
        public (Vector3 Origin, Vector3 Direction) GetRayFromViewport(float viewportLeft, float viewportTop, float viewportW, float viewportH, float mouseX, float mouseY)
        {
            float ndcX = (mouseX - viewportLeft) / viewportW * 2f - 1f;
            float ndcY = 1f - (mouseY - viewportTop) / viewportH * 2f;

            Matrix4 view = GetViewMatrix();
            Matrix4 proj = GetProjectionMatrix();
            Matrix4 invViewProj = Matrix4.Invert(proj * view);

            Vector4 clipNear = new Vector4(ndcX, ndcY, -1f, 1f);
            Vector4 clipFar = new Vector4(ndcX, ndcY, 1f, 1f);

            Vector4 worldNear4 = invViewProj * clipNear;
            Vector4 worldFar4 = invViewProj * clipFar;
            if (MathF.Abs(worldNear4.W) < 1e-6f) worldNear4.W = 1f;
            if (MathF.Abs(worldFar4.W) < 1e-6f) worldFar4.W = 1f;

            Vector3 worldNear = new Vector3(worldNear4.X / worldNear4.W, worldNear4.Y / worldNear4.W, worldNear4.Z / worldNear4.W);
            Vector3 worldFar = new Vector3(worldFar4.X / worldFar4.W, worldFar4.Y / worldFar4.W, worldFar4.Z / worldFar4.W);

            Vector3 origin = worldNear;
            Vector3 direction = Vector3.Normalize(worldFar - worldNear);
            return (origin, direction);
        }
    }
}

namespace _3D_project.World
{
    public struct Block
    {
        public byte ID; // 0 = Air, 1 = Solid

        public bool IsActive => ID != 0;

        public Block(byte id)
        {
            ID = id;
        }
    }
}

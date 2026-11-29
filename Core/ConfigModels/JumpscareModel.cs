namespace Core.ConfigModels
{
    public class JumpscareModel
    {
        public class JumpscareList
        {
            public List<Jumpscare> Jumpscares { get; set; } = [];
        }
        public class Jumpscare
        {
            public string Name { get; set; } = string.Empty;
            public string AssetsPath { get; set; } = string.Empty;
            public byte FrameAmount { get; set; }
            public ushort FrameFrequency { get; set; }
            public bool IsCustom { get; set; }
            public List<string> FramePaths { get; set; } = [];
            public string? AudioPath { get; set; }
        }
    }
}

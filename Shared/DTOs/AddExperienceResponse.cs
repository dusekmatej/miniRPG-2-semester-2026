using miniRPG.Enums;

namespace Shared.DTOs;

public class AddExperienceResponse
{
    public SkillType Type { get; set; }
    public int NewLevel { get; set; }
    public int NewExperience { get; set; }
    public int NeededForNextLevel { get; set; }
    public bool LeveledUp { get; set; }
}
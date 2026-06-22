using miniRPG.Enums;

namespace Shared.DTOs;

public class AddExperienceRequest
{
    public SkillType Type { get; set; }
    public int CurrentLevel { get; set; }
    public int CurrentExperience { get; set; }
    public int Amount { get; set; }
}
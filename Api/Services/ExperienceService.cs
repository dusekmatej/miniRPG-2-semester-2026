using Shared.DTOs;

namespace Api.Services;

public class ExperienceService
{
    public const int MaxLevel = 100;
    
    private float BaseExperience = 8f;
    private float Exponent = 1.5f; 
    
    public int GetRequiredExperience(int currentLevel)
    {
        return (int)MathF.Floor (BaseExperience * MathF.Pow(currentLevel, Exponent));
    }
    
    public AddExperienceResponse AddExperience(AddExperienceRequest req)
    {
        var level = req.CurrentLevel;
        var experience = req.CurrentExperience + req.Amount;
        var levelUp = false;
        
        while (level < MaxLevel && experience >= GetRequiredExperience(level))
        {
            var cost = GetRequiredExperience(req.CurrentLevel);
            experience -= cost;
            levelUp = true;
            level++;
        }

        var res = new AddExperienceResponse
        {
            Type = req.Type,
            NewLevel = level,
            NewExperience = req.CurrentExperience,
            NeededForNextLevel = GetRequiredExperience(req.CurrentLevel),
            LeveledUp = levelUp
        };

        return res;
    }
}
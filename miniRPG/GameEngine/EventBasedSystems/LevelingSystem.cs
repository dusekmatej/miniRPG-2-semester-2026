using miniRPG.Enums;
using miniRPG.GameEngine.Components;
using miniRPG.GameEngine.Core;
using miniRPG.GameEngine.Core.Events;
using miniRPG.GameEngine.DataObjects;
using miniRPG.GameEngine.Network;

namespace miniRPG.GameEngine.EventBasedSystems;

public class LevelingSystem
{
    private World _world;
    
    public LevelingSystem(World world)
    {
        _world = world;

        _world.EventBus.Subscribe<RockBrokenEvent>(OnRockBrokenAsync);
        _world.EventBus.Subscribe<EnemyDeathEvent>(OnEnemyDeath);
    }

    private async void OnRockBrokenAsync(RockBrokenEvent e)
    {
        Console.WriteLine("OnRockBrokenAsync called.");
        try
        {
            await OnRockBroken(e);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error occurred while handling rock broken event: {ex.Message}");
        }
    }
    

    private void AddExperience(SkillsComponent skillsComponent, SkillType skillType, int amount)
    {
        var skill = skillsComponent.Skills[skillType];
        skill.CurrentExperience += amount;

        while (skill.Level < SkillObject.MaxLevel && skill.CurrentExperience >= skill.NextLevelExperience)
        {
            var cost = skill.NextLevelExperience;
            skill.CurrentExperience -= cost;
            skill.Level++;
            
            _world.EventBus.Post(new LevelUpEvent( skill.Level ));
        }
        
        _world.EventBus.Post(new ExperienceGainedEvent(skillType, skill.Level, skill.CurrentExperience, skill.NextLevelExperience, amount));
    }
    

    private async Task OnRockBroken(RockBrokenEvent e)
    {
        var oreComponent = e.Target.GetComponent<OreComponent>();
        var skillsComponent = e.Source.GetComponent<SkillsComponent>();

        if (oreComponent == null || skillsComponent == null)
            return;

        var miningSkill = skillsComponent.Skills[SkillType.Mining];
        var res = await SkillsApiClient.RequestGain(SkillType.Mining, miningSkill.Level, miningSkill.CurrentExperience,
            oreComponent.XpAward);

        miningSkill.Level = res.NewLevel;
        miningSkill.CurrentExperience = res.NewExperience;
        _world.EventBus.Post(new ExperienceGainedEvent(res.Type, miningSkill.Level, miningSkill.CurrentExperience,
            res.NeededForNextLevel, oreComponent.XpAward));
        
        
        if (res.LeveledUp) _world.EventBus.Post(new LevelUpEvent( miningSkill.Level ));
            
    }

    private void OnEnemyDeath(EnemyDeathEvent e)
    {
        var enemyComponent = e.Target.GetComponent<EnemyComponent>();
        var skillsComponent = e.Source.GetComponent<SkillsComponent>();

        if (enemyComponent == null || skillsComponent == null) return;
        
    }
}
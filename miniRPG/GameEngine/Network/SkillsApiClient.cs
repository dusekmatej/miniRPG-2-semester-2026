using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using miniRPG.Enums;
using Shared.DTOs;

namespace miniRPG.GameEngine.Network;

public class SkillsApiClient
{
    private static readonly HttpClient _client = new()
    {
        BaseAddress = new Uri("http://localhost:5069/")
    };

    public static async Task<AddExperienceResponse> RequestGain(SkillType type, int currentLevel, int currentXp, int xpGain)
    {
        Console.WriteLine();
        var data = new AddExperienceRequest()
        {
            Type = type,
            CurrentLevel = currentLevel,
            CurrentExperience = currentXp,
            Amount = xpGain
        };

        try
        {
            Console.WriteLine("Fetching handshake/get!");
            var res = await _client.GetAsync("handshake/get");
            Console.WriteLine(res.Content.ReadAsStringAsync().Result);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Handshake Error: {ex.Message}");
        }
        
        try
        {
            Console.WriteLine("Fetching gain-xp!");
            var res = await _client.PostAsJsonAsync("api/skills/gain-xp", data);

            if (res.StatusCode == HttpStatusCode.OK)
            {
                return await res.Content.ReadFromJsonAsync<AddExperienceResponse>();
            }
        }
        catch (Exception ex)
        { 
            Console.WriteLine($"API Error: {ex.Message}");
        }

        return null;
    }
}
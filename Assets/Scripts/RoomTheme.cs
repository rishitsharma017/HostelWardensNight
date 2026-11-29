using UnityEngine;

/// <summary>
/// The "mood" of one room's furniture set: the colour, brightness and flicker of the room light.
/// NightRandomizer moves whole furniture sets between rooms every night, and this travels with
/// the set, so the light always matches the furniture (red light with the bloody bed, etc.).
/// </summary>
public class RoomTheme : MonoBehaviour
{
    [SerializeField] private string themeName = "Room";
    [SerializeField] private Color lightColour = Color.white;
    [SerializeField] private float lightIntensity = 2.5f;
    [SerializeField] private float flickersPerMinute = 0f;   // 0 = steady light

    public string ThemeName => themeName;

    /// <summary>Called by the builder to fill in the values.</summary>
    public void Init(string name, Color colour, float intensity, float flicker)
    {
        themeName = name;
        lightColour = colour;
        lightIntensity = intensity;
        flickersPerMinute = flicker;
    }

    /// <summary>Makes a room's light match this theme.</summary>
    public void ApplyTo(Light roomLight)
    {
        if (roomLight == null) return;
        roomLight.color = lightColour;
        FlickerLight flicker = roomLight.GetComponent<FlickerLight>();
        if (flicker != null) flicker.Configure(lightIntensity, flickersPerMinute, false);
        else roomLight.intensity = lightIntensity;
    }
}

using UnityEngine;

public sealed class DealerCatalog : ScriptableObject
{
    public GameObject[] cars, buildings, industrial, trees, props, people;
    public RuntimeAnimatorController[] peopleControllers;
    public Texture2D asphalt, asphaltNormal, concrete, sky, sportPalette, suburbanPalette, industrialPalette, propPalette;
    public Shader surfaceShader, skyShader;
    public AudioClip engine, engineLow, engineStart;
}

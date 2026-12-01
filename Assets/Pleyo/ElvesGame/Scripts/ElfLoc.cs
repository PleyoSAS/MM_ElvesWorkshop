using System.Collections.Generic;
using PleyoDLL.Interface;

/// <summary>FR / EN texts, language from the config file ("Lang"). Add a language by adding a table.</summary>
public static class ElfLoc
{
    static readonly Dictionary<string, string> _fr = new Dictionary<string, string>
    {
        { "TITLE", "L'atelier des lutins" },
        { "JUMP_TO_PLAY", "Sautez pour jouer !" },
        { "TUTO_1", "Sautez pour rejoindre la chaîne !" },
        { "TUTO_2", "Atterrissez sur votre bouton quand un jouet passe sous votre machine" },
        { "TUTO_3", "Jouet raté = cadeau inachevé : ne le chargez pas !" },
        { "TUTO_TRAP", "Cadeau inachevé ou piège = ne le chargez pas !" },
        { "TUTO_JOIN", "Sautez une fois pour rejoindre !" },
        { "TUTO_JUMP", "Sautez !" }, { "TUTO_READY", "Prêt !" },
        { "TUTO_STEPS", "Chaque machine transforme le jouet" },
        { "TUTO_STEPS_SHORT", "Sautez quand le jouet passe" }, { "TUTO_DONT", "Ne le chargez pas !" },
        { "GO", "C'est parti !" },
        { "MALFUNCTION", "Machine détraquée !" },
        { "DARK_SANTA", "Le méchant arrive !" },
        { "SANTA", "Oh oh oh ! Cadeaux dorés !" },
        { "SWITCH", "Changement de poste !" }, { "RUSH", "Rush de cadeaux !" },
        { "SANTA_THANKS", "Je vous remercie pour votre aide !" },
        { "VILLAIN_SNEAK", "Ces cadeaux seront les miens !" },
        { "SANTA_HELP", "J'ai besoin de votre aide pour fabriquer les cadeaux pour les enfants !" },
        { "STEP_0", "Sculpter" }, { "STEP_1", "Peindre" }, { "STEP_2", "Emballer" }, { "STEP_3", "Charger" },
        { "GIFTS", "Cadeaux livrés" },
        { "UNFINISHED", "Cadeaux inachevés chargés" },
        { "TEAMS", "Équipes" },
        { "SYNC_OK", "Synchro !" },
        { "SYNC_KO", "Ensemble !" },
        { "MISSED", "Raté !" },
        { "TIME_UP", "Temps écoulé !" },
        { "RESULTS", "Bravo les lutins !" },
        { "BEST_TEAM", "Meilleure équipe" },
        { "FUN", "Le Père Noël va avoir des surprises..." },
        { "ROBOT", "Robot" },
    };

    static readonly Dictionary<string, string> _en = new Dictionary<string, string>
    {
        { "TITLE", "Elves' Workshop" },
        { "JUMP_TO_PLAY", "Jump to play!" },
        { "TUTO_1", "Jump to join the assembly line!" },
        { "TUTO_2", "Land on your button when a toy passes under your machine" },
        { "TUTO_3", "Missed toy = unfinished gift: don't load it!" },
        { "TUTO_TRAP", "Unfinished gift or trap = don't load it!" },
        { "TUTO_JOIN", "Jump once to join!" },
        { "TUTO_JUMP", "Jump!" }, { "TUTO_READY", "Ready!" },
        { "TUTO_STEPS", "Each machine transforms the toy" },
        { "TUTO_STEPS_SHORT", "Jump when the toy passes" }, { "TUTO_DONT", "Don't load it!" },
        { "GO", "Let's go!" },
        { "MALFUNCTION", "Machine malfunction!" },
        { "DARK_SANTA", "The villain is here!" },
        { "SANTA", "Ho ho ho! Golden gifts!" },
        { "SWITCH", "Switch stations!" }, { "RUSH", "Gift rush!" },
        { "SANTA_THANKS", "Thank you for your help!" },
        { "VILLAIN_SNEAK", "These gifts will be mine!" },
        { "SANTA_HELP", "I need your help to make the gifts for the children!" },
        { "STEP_0", "Carve" }, { "STEP_1", "Paint" }, { "STEP_2", "Wrap" }, { "STEP_3", "Load" },
        { "GIFTS", "Gifts delivered" },
        { "UNFINISHED", "Unfinished gifts loaded" },
        { "TEAMS", "Teams" },
        { "SYNC_OK", "In sync!" },
        { "SYNC_KO", "Together!" },
        { "MISSED", "Missed!" },
        { "TIME_UP", "Time's up!" },
        { "RESULTS", "Well done, elves!" },
        { "BEST_TEAM", "Best team" },
        { "FUN", "Santa is in for a few surprises..." },
        { "ROBOT", "Robot" },
    };

    static bool? _isFrench;

    public static bool IsFrench()
    {
        if (_isFrench == null)
        {
            PleyoDLL_ConfigurationFileExtended config = PleyoDLL_ConfigurationFileExtended.LoadConfigurationData();
            _isFrench = config != null && !string.IsNullOrEmpty(config.Lang) && config.Lang.ToUpperInvariant().StartsWith("FR");
        }
        return _isFrench.Value;
    }

    public static string Get(string key)
    {
        Dictionary<string, string> table = IsFrench() ? _fr : _en;
        return table.TryGetValue(key, out string text) ? text : key;
    }
}

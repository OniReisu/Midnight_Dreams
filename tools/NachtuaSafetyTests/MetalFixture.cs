static class Daily {    public static (string Metal, int Target) Needed(System.Func<string, int> count, bool memberQuest)
    {
        bool Has(params string[] names) => System.Array.Exists(names, name => count(name) > 0);
        if (memberQuest)
        {
            if (Has("Sepulchure's DoomKnight Armor")) return ("", 0);
            if (!Has("Arsenic", "Accursed Arsenic", "Accursed Arsenic of Doom", "Daggers of Destruction", "Shadow Daggers of Destruction", "Necrotic Daggers of Destruction")) return ("Arsenic", 1);
            if (!Has("Chromium", "Calamitous Chromium", "Calamitous Chromium of Doom", "Broadsword of Bane", "Shadow Broadsword of Bane", "Necrotic Broadsword of Bane")) return ("Chromium", 1);
            if (!Has("Rhodium", "Reprehensible Rhodium", "Reprehensible Rhodium of Doom", "Bow to the Shadows", "ShadowBow of the Shadows", "Shadow Bow of the Shadows", "Necrotic Bow of the Shadow", "Necrotic Bow of the Shadows")) return ("Rhodium", 1);
            return ("", 0);
        }

        if (!Has("Blinding Light of Destiny", "Sanctified Light of Destiny"))
        {
            if (!Has("Silver", "Sanctified Silver", "Sanctified Silver of Destiny", "Bow of Destiny", "Bright Bow of Destiny", "Blinding Bow of Destiny")) return ("Silver", 1);
            if (!Has("Copper", "Celestial Copper", "Celestial Copper of Destiny", "Mace of Destiny", "Bright Mace of Destiny", "Blinding Mace of Destiny")) return ("Copper", 1);
            if (!Has("Barium", "Blessed Barium", "Blessed Barium of Destiny", "Blade of Destiny", "Bright Blade of Destiny", "Blinding Blade of Destiny")) return ("Barium", 1);
        }
        if (!Has("Sanctified Light of Destiny"))
        {
            if (!Has("Gold", "Glorious Gold", "Glorious Gold of Destiny")) return ("Gold", 1);
            if (!Has("Platinum", "Pious Platinum", "Pious Platinum of Destiny")) return ("Platinum", 1);
        }
        if (Has("Blinding Light of Destiny", "Sanctified Light of Destiny") && !Has("Necrotic Sword of Doom"))
        {
            int aura = Has("Unenhanced Aura", "Energized Aura", "Necrotic Sword's Aura") ? 1 : 0;
            int blade = Has("Necrotic Sword's Blade") ? 3 : Has("Energized Blade") ? 2 : Has("Unenhanced Doom Blade") ? 1 : 0;
            int target = 4 - aura - blade - count("Barium of Doom");
            if (count("Barium") < target) return ("Barium", target);
        }
        return ("", 0);
    }

}

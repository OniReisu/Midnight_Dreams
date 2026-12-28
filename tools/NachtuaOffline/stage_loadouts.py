from pathlib import Path
import os, shutil
root=Path.cwd()
stage=root/'deliverables'/'UltraLoadoutGate'
for label,src in [('installed',Path(os.environ['APPDATA'])/'VibeSkua/Scripts'),('working',root/'NachtsUltras-ClassData/working')]:
 for rel in ['NachtsUltras/NachtuaUltraCore.cs','NachtuaCore/Includes/NachtsUltras/NachtuaUltraCore.cs']:
    f=src/rel
    b=stage/'before'/label/rel
    b.parent.mkdir(parents=True,exist_ok=True)
    if not b.exists(): shutil.copy2(f,b)
    assert f.read_bytes()==b.read_bytes()
    t=f.read_bytes().decode()
    nl='\r\n' if '\r\n' in t else '\n'
    t=t.replace('\r\n','\n')
    def sub(a,b):
        global t
        assert t.count(a)==1,(f,a)
        t=t.replace(a,b)
    i=t.index('        Core.Logger(\n            $"No built-in preset')
    j=t.index('\n    }',i)
    t=t[:i]+'''        throw new InvalidOperationException(
            $"No Ultra loadout for '{className}'. Choose a class with a configured preset before starting.");'''+t[j:]
    t=t.replace('A class with no built-in preset gets a plain 1-2-3-4 rotation so it can still be tried.', 'Unknown classes are rejected before equipment changes.')
    sub('    private void UsePotion(string itemName, PotionCategory category)\n    {','''    private void UsePotion(string itemName, PotionCategory category)
    {
        if (Bot.ShouldExit) return;
        if (!IsSupportedPotion(itemName, category))
            throw new InvalidOperationException($"Unsupported Ultra {category}: {itemName}");
        ApplyUltraPotion(itemName, category);
        if (Bot.ShouldExit) return;
        string aura = GetPotionAuraName(itemName);
        // Allow a late update without consuming another dose.
        for (int i = 0; i < 8 && !Bot.ShouldExit; i++)
        {
            if (Bot.Self.HasActiveAura(aura)) return;
            Bot.Sleep(250);
        }
        if (!Bot.ShouldExit && !Bot.Self.HasActiveAura(aura))
            throw new InvalidOperationException(
                $"Ultra setup stopped for {Bot.Player.CurrentClass?.Name}: missing {itemName} ({aura}).");
    }

    private void ApplyUltraPotion(string itemName, PotionCategory category)
    {''')
    i=t.index('    private void PrepareEnhancementSlot(')
    j=t.index('\n    {',i)
    signature=t[i:j]
    sub(signature,'''    private WeaponSpecial selectedUltraWeapon;
    private int selectedUltraLevel;

'''+signature+'''
    {
        if (Bot.ShouldExit) return;
        selectedUltraWeapon = weaponSpecial;
        selectedUltraLevel = 0;
        ApplyUltraEnhancement(slot, type, capeSpecial, helmSpecial, weaponSpecial,
            warnForElysiumUnlock, weaponFallbacks);
        if (Bot.ShouldExit) return;
        // Only a fallback explicitly selected by the unlock checks can pass.
        for (int i = 0; i <= 10 && !Bot.ShouldExit; i++)
        {
            InventoryItem? item = GetEquippedEnhancementItem(slot);
            if (selectedUltraLevel > 0 && item != null && IsRequestedEnhancement(
                item, slot, type, capeSpecial, helmSpecial, selectedUltraWeapon, selectedUltraLevel))
                return;
            if (i < 10) Bot.Sleep(250);
        }
        if (!Bot.ShouldExit)
            throw new InvalidOperationException($"Ultra setup stopped for {Bot.Player.CurrentClass?.Name}: "
                + $"{slot} did not verify {GetRequestedEnhancementName(slot, type, capeSpecial, helmSpecial, selectedUltraWeapon)}.");
    }

'''+signature.replace('PrepareEnhancementSlot','ApplyUltraEnhancement'))
    i=t.index('            InventoryItem? candidate = FindEnhancedCandidate',i)
    t=t[:i]+'            selectedUltraLevel = enhancement.Level;\n'+t[i:]
    dest=stage/'after'/label/rel
    dest.parent.mkdir(parents=True,exist_ok=True)
    dest.write_bytes(t.replace('\n',nl).encode())
    print(label,rel)

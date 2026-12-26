/// <summary>Batch mode: builds what the table hears and sees in one go (-executeMethod XMageAll.Build).</summary>
public static class XMageAll
{
    public static void Build()
    {
        XMageEffects.Build();
        XMageTableSounds.Build();
        XMageSoundCues.Build();
    }
}

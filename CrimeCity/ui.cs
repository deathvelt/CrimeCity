using CrimeCity.Classes;
using Spear.AudioSystem.OpenAl;
using Spear.UI;

namespace CrimeCity.Ui;

public class GameMenu<T> : Listbox<T>
{
    public GameMenu(UiContext ui, string name, T[] choices, Action<T>? onClick = null, bool? announceCount = null, Func<T, string>? format = null) : base(ui, name, choices, onClick, announceCount, format)
    {
    }

    public override void GainFocus()
    {
        base.GainFocus();
        GameSystems.Provider.GetRequiredService<AudioEngine>().Play("ui/menuopen.ogg", SoundOptions.Plain);
    }

    public override void AnnounceCurrentElement()
    {
        base.AnnounceCurrentElement();
        GameSystems.Provider.GetRequiredService<AudioEngine>().Play("ui/click.ogg", SoundOptions.Plain);
    }

    public override void TriggerIfApplicable()
    {
        base.TriggerIfApplicable();
        GameSystems.Provider.GetRequiredService<AudioEngine>().Play("ui/confirm.ogg", SoundOptions.Plain);
    }
}
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using Spear.UI;
using CrimeCity.Forms;
using CrimeCity.Shared.Maps;

namespace CrimeCity.States;

public class BuilderMenu : State
{
    private readonly Map _map;
    private List<UIPanel> _panels = new();
    private int _panelIndex;
    private UIPanel? _currentPanel => _panels.Count == 0 ? null : _panels[_panelIndex];
    private readonly ITts _tts;
    private readonly IInput _input;
    private readonly StateManager _stateManager;
    private readonly UiContext _ui;
    // Each element opens its form by naming its type with typeof right here, which lets native AOT see which type's fields and properties the form reads and keep them.
    private static readonly Dictionary<string, Action<BuilderMenu>> ElementMapping = new()
    {
        {"platform", menu => menu.SetupElementPanel(typeof(TileRange))}
    };

    public Dictionary<Type, Action<Button>> _typeToSerializer;



    public BuilderMenu(Map map)
    {
        _stateManager = GameSystems.Provider.GetRequiredService<StateManager>();
        _tts = GameSystems.Provider.GetRequiredService<ITts>();
        _input = GameSystems.Provider.GetRequiredService<IInput>();
        _ui = GameSystems.Provider.GetRequiredService<UiContext>();
        _map = map;


        _typeToSerializer = new()
        {
            {typeof(TileRange), CreateTileRange}
        };
        var mainPanel = new UIPanel(_ui);
        mainPanel.AddWidget(
                new Listbox<string>(_ui, "Elements", choices: ["platform"], onClick: value =>
                {
                    if (ElementMapping.TryGetValue(value, out Action<BuilderMenu>? open))
                        open(this);
                })
            );
        AddPanel(mainPanel, moveTo: true);
    }

    public void AddPanel(UIPanel panel, bool moveTo = false)
    {
        _panels.Add(panel);
        if (moveTo)
        {
            _panelIndex = _panels.Count - 1;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public void SetupElementPanel([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields)] Type elementType)
    {
        Console.WriteLine(elementType);
        var members = new List<MemberInfo>();
        members.AddRange(elementType.GetProperties(BindingFlags.Public | BindingFlags.Instance));
        members.AddRange(elementType.GetFields(BindingFlags.Public | BindingFlags.Instance));
        var newPanel = FormPanelBuilder.BuildPanelWithForm(_ui, members);
        var submitButton = new Button(_ui, "submit");
        if (_typeToSerializer.TryGetValue(elementType, out var serializerFunc))
        {
            submitButton.OnClicked = serializerFunc;
        }
        newPanel.AddWidget(submitButton);
        AddPanel(newPanel, true);
    }



    public override void OnInput(GameTime gameTime)
    {
        if (_input.KeyPressed(Keys.Escape))
        {
            _tts.Speak("Canceled.");
            _stateManager.RootState?.Pop();
        }
        _currentPanel?.Update(gameTime);
    }

    public void CreateTileRange(Button button)
    {
        if (button.ParentPanel is not UIPanel panel) throw new InvalidOperationException("Parent panel not found.");
        CoordinateRange coordinates = ExtractCoordinateRangeFrom(panel);
        TerrainType tileType = Enum.Parse<TerrainType>(panel.GetWidgetValue<string>("tile type")!);
        _tts.Speak($"You have a {tileType} from {coordinates.MinX} to {coordinates.MaxX} x I dont feel like writing out the other shit but this is a test if this message shows up it means 1 step from the builder menu is taken off. but holy shit I spent so long doing this this is shameful!  mfo I must work faster ABCDEFGH");
    }





    public static CoordinateRange ExtractCoordinateRangeFrom(UIPanel panel) =>
        new(ReadInt(panel, "minX"), ReadInt(panel, "maxX"), ReadInt(panel, "minY"), ReadInt(panel, "maxY"), ReadInt(panel, "minZ"), ReadInt(panel, "maxZ"));

    private static int ReadInt(UIPanel panel, string fieldName) =>
        panel.GetWidget<TextBox>(fieldName) is TextBox field && field.TryParse(out int value)
            ? value
            : throw new FormatException($"The '{fieldName}' field needs a whole number.");
}
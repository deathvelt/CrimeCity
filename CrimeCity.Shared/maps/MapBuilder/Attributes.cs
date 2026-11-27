namespace CrimeCity.Shared.Maps;

public enum FormWidget
{
    CoordinateRange3D,
    Textbox,
    listbox,
}



[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public abstract class FormAttribute : Attribute
{
    public virtual FormWidget WidgetType { get; set; }
    public virtual string Label { get; set; } = default!;
}


public class TextBoxAttribute : FormAttribute
{
    public override FormWidget WidgetType => FormWidget.Textbox;
    public bool NumericOnly { get; set; }

    public TextBoxAttribute(string label, bool numericOnly = false)
    {
        Label = label;
        NumericOnly = numericOnly;
    }
}

public class ListBoxAttribute : FormAttribute
{
    public override FormWidget WidgetType => FormWidget.listbox;
    public object ChoiceSet { get; set; }



    public ListBoxAttribute(string label, object choiceSet)
    {
        Label = label;
        ChoiceSet = choiceSet;
    }
}

public class CoordinateRangeTextBoxesAttribute : FormAttribute
{
    public CoordinateRangeTextBoxesAttribute()
    {
    }
}
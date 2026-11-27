using System.Reflection;
using CrimeCity.Shared.Maps;
using Spear.UI;

namespace CrimeCity.Forms;

public class FormPanelBuilder
{
    public static UIPanel BuildPanelWithForm(UiContext ui, List<MemberInfo> formMembers)
    {
        UIPanel newPanel = new(ui);
        foreach (var member in formMembers)
        {
            Console.WriteLine($"{member.Name}");
            foreach (var attr in Attribute.GetCustomAttributes(member))
            {
                if (attr is TextBoxAttribute textboxInfo)
                {
                    newPanel.AddWidget(new TextBox(ui, name: textboxInfo.Label, numeric: textboxInfo.NumericOnly));
                }

                else if (attr is CoordinateRangeTextBoxesAttribute coordRange)
                {
                    string[] labels = ["minX", "maxX", "minY", "maxY", "minZ", "maxZ"];
                    foreach (string label in labels)
                    {
                        newPanel.AddWidget(new TextBox(ui, label, numeric: true));
                    }
                }

                else if (attr is ListBoxAttribute listBoxInfo)
                {
                    if (listBoxInfo.ChoiceSet is Type enumType)
                        newPanel.AddWidget(new Listbox<string>(ui, name: listBoxInfo.Label, choices: Enum.GetNames(enumType)));
                    else
                        newPanel.AddWidget(new Listbox<object>(ui, name: listBoxInfo.Label, choices: [listBoxInfo.ChoiceSet]));
                }
            }
        }

        return newPanel;
    }
}
using System.Drawing;
using System.Windows.Forms;

namespace ServiceBusExplorer.UIHelpers
{
    /// <summary>
    /// The light colors shared by all windows, for UI that is built in code instead of in the designer.
    /// </summary>
    internal static class HouseStyle
    {
        internal static Color Background { get; } = Color.FromArgb(215, 228, 242);
        internal static Color Accent { get; } = Color.FromArgb(153, 180, 209);

        internal static Button Apply(Button button)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.BackColor = Background;
            button.ForeColor = SystemColors.ControlText;
            button.FlatAppearance.BorderColor = Accent;
            button.FlatAppearance.MouseDownBackColor = Accent;
            button.FlatAppearance.MouseOverBackColor = Accent;
            return button;
        }
    }
}

using Godot;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>Возрастная пирамида: мужчины слева, женщины справа, пятилетние группы снизу вверх (0–4 … 80+).</summary>
public partial class AgePyramid : Control
{
    const int Groups = 17;
    float LabelWidth => Large ? 64 : 34;
    int FontSize => Large ? 14 : 11;
    bool _large;
    int _hover = -1;

    /// <summary>Крупная — на экране «Население»: подписан каждый второй возраст, под курсором — сколько людей.</summary>
    public bool Large
    {
        get => _large;
        set
        {
            _large = value;
            CustomMinimumSize = new Vector2(0, value ? 330 : 176);
        }
    }
    const float RowGap = 2;

    static Color MaleColor => UiTheme.Info;
    static readonly Color FemaleColor = Color.FromHtml("#b5607f");

    IReadOnlyList<double>? _ages;
    double[] _shown = new double[Groups * 2];

    public AgePyramid()
    {
        CustomMinimumSize = new Vector2(0, 176);
        MouseFilter = MouseFilterEnum.Stop;
    }

    public void Show(IReadOnlyList<double>? ages)
    {
        _ages = ages;
        if (ages == null)
            return;
        var total = ages.Sum();
        _summary = $"До 15 лет: {Share(0, 2)}, 15–64: {Share(3, 12)}, 65 и старше: {Share(13, 16)}.";
        string Share(int from, int to)
        {
            var sum = 0.0;
            for (var g = from; g <= to; g++)
                sum += ages[g] + ages[Groups + g];
            return Fmt.Value("percent", sum / total * 100);
        }
        QueueRedraw();
    }

    string _summary = "";

    float RowHeight => (Size.Y - FontSize - 5) / Groups;

    int GroupAt(float y) => y < 0 || y >= RowHeight * Groups ? -1 : Math.Clamp(Groups - 1 - (int)(y / RowHeight), 0, Groups - 1);

    static string AgeName(int group) => group == Groups - 1 ? "80 лет и старше" : $"{group * 5}–{group * 5 + 4} лет";

    public override string _GetTooltip(Vector2 atPosition) =>
        _ages == null ? "" : GroupAt(atPosition.Y) is >= 0 and var g
            ? $"{AgeName(g)}\nМужчины: {Fmt.People(_ages[g])}\nЖенщины: {Fmt.People(_ages[Groups + g])}" + (Large ? "" : "\n\n" + _summary) : _summary;

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion motion)
            Hover(GroupAt(motion.Position.Y));
    }

    public override void _Notification(int what)
    {
        if (what == (int)NotificationMouseExit)
            Hover(-1);
    }

    void Hover(int group)
    {
        if (group == _hover)
            return;
        _hover = group;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        // Полоски плавно доезжают до новых значений, когда меняется страна или проходит время.
        if (_ages == null)
            return;
        var k = 1 - Mathf.Exp(-10 * (float)delta);
        var changed = false;
        for (var i = 0; i < _shown.Length; i++)
        {
            var target = _ages[i];
            if (Math.Abs(_shown[i] - target) <= Math.Max(1, target * 1e-4))
                continue;
            _shown[i] += (target - _shown[i]) * k;
            changed = true;
        }
        if (changed)
            QueueRedraw();
    }

    public override void _Draw()
    {
        if (_ages == null)
            return;
        var size = Size;
        var max = _shown.Max();
        if (max <= 0)
            return;
        var half = (size.X - LabelWidth) / 2;
        var rowHeight = RowHeight;
        var font = UiTheme.Regular;
        for (var g = 0; g < Groups; g++)
        {
            var y = (Groups - 1 - g) * rowHeight;
            var male = (float)(_shown[g] / max) * (half - 4);
            var female = (float)(_shown[Groups + g] / max) * (half - 4);
            if (g == _hover)
                DrawRect(new Rect2(0, y, size.X, rowHeight), UiTheme.Tint(0.08f));
            DrawRect(new Rect2(half - male, y + RowGap / 2, male, rowHeight - RowGap), MaleColor);
            DrawRect(new Rect2(half + LabelWidth, y + RowGap / 2, female, rowHeight - RowGap), FemaleColor);
            if (Large ? g % 2 == 0 : g % 4 == 0 || g == Groups - 1)
            {
                var label = g == Groups - 1 ? "80+" : Large ? $"{g * 5}–{g * 5 + 4}" : (g * 5).ToString();
                var w = font.GetStringSize(label, HorizontalAlignment.Left, -1, FontSize).X;
                DrawString(font, new Vector2(half + (LabelWidth - w) / 2, y + rowHeight / 2 + FontSize * 0.36f), label, HorizontalAlignment.Left, -1, FontSize, UiTheme.TextMuted);
            }
        }
        DrawString(font, new Vector2(0, size.Y - 2), "мужчины", HorizontalAlignment.Left, -1, FontSize, UiTheme.Readable(MaleColor));
        var fw = font.GetStringSize("женщины", HorizontalAlignment.Left, -1, FontSize).X;
        DrawString(font, new Vector2(size.X - fw, size.Y - 2), "женщины", HorizontalAlignment.Left, -1, FontSize, UiTheme.Readable(FemaleColor));
    }
}

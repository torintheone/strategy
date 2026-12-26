using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;

namespace Politeconomy.Sim.Text;

/// <summary>Действие в карточке страны: название, пояснение, надпись на кнопке и команда дипломатии (visit, propose:вид, aid, lift) или open:экран.</summary>
public sealed record DossierAction(string Name, string Text, string Button, string Command, bool Enabled = true);

/// <summary>Короткая карточка чужой страны: какие действия предложить. Остальные — на экране «Дипломатия».</summary>
public static class DossierText
{
    /// <summary>
    /// Не больше трёх действий. В войне — только переход к переговорам; иначе визит, один договор (первый, на который согласятся,
    /// а если таких нет — самый доступный с причиной отказа) и помощь, а при наших санкциях вместо помощи — их снятие.
    /// </summary>
    public static IReadOnlyList<DossierAction> Actions(GameData data, PartnerSnapshot partner)
    {
        if (partner.War?.WarId != null)
            return [new("Идёт война", "Перемирие и условия мира — на экране «Дипломатия»", "Переговоры", "open:wars")];

        var b = data.DiplomacyBalance;
        var visit = !partner.CanVisit ? "Вы недавно там были"
            : partner.Relations < b.VisitCriticismBelow ? $"Отношения {Fmt.Signed(b.VisitRelations, 0)}, но дома визит раскритикуют"
            : $"Отношения {Fmt.Signed(b.VisitRelations, 0)}, раз в {Fmt.Plural(b.VisitMonths, "месяц", "месяца", "месяцев")}";
        var actions = new List<DossierAction> { new("Визит главы", visit, "Поехать", "visit", partner.CanVisit) };

        var open = data.Diplomacy.Treaties.Where(t => !partner.Treaties.Contains(t.Id)).ToList();
        if ((open.FirstOrDefault(t => Offer(partner, t.Id).Accepts) ?? open.MinBy(t => t.MinRelations)) is { } treaty)
        {
            var (accepts, reason) = Offer(partner, treaty.Id);
            actions.Add(new(treaty.Name, accepts || reason.Length == 0 ? treaty.Description : reason, "Предложить", "propose:" + treaty.Id, accepts));
        }

        actions.Add(partner.OurSanction != null
            ? new("Наши санкции", "Торговля восстановится, ответные санкции тоже снимут", "Снять", "lift")
            : new("Помощь деньгами", $"Займём {Fmt.Number(b.AidShare, 2)}% своего ВВП, их долг уменьшится", "Помочь", "aid"));
        return actions;
    }

    static (bool Accepts, string Reason) Offer(PartnerSnapshot partner, string treaty) =>
        partner.Offers.TryGetValue(treaty, out var offer) ? offer : (false, "");
}

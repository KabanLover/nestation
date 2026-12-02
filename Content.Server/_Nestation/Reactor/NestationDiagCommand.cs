// Nestation CC BY-NC 3.0
using Content.Server.Administration;
using Content.Shared._Nestation.Reactor;
using Content.Shared.Administration;
using Robust.Shared.Console;
using Robust.Shared.GameObjects;

namespace Content.Server._Nestation.Reactor;

[AdminCommand(AdminFlags.Mapping)]
public sealed partial class NestationDiagCommand : LocalizedEntityCommands
{
    public override string Command => "nestation_diag";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        var plant = EntityManager.System<NestationPlantSystem>();
        var graph = EntityManager.System<NestationGraphSystem>();
        var query = EntityManager.EntityQueryEnumerator<NestationReactorCoreComponent>();
        var found = false;

        while (query.MoveNext(out var coreUid, out _))
        {
            found = true;
            var c = plant.BuildContext(coreUid);
            shell.WriteLine($"Реактор {coreUid}");

            Row(shell, "Парогенератор на горячей нитке", c.SteamGeneratorUid != null, coreUid, NestationPortRole.ReactorHot, graph, true);
            Row(shell, "ГЦН на холодной нитке", c.PrimaryPumpUid != null, coreUid, NestationPortRole.ReactorCold, graph, true);
            Row(shell, "Первый контур замкнут (выход парогенератора к ГЦН)", c.PrimaryClosed, c.SteamGeneratorUid, NestationPortRole.SgPrimaryOut, graph, c.SteamGeneratorUid != null);
            Row(shell, "Турбина на паровой линии", c.TurbineUid != null, c.SteamGeneratorUid, NestationPortRole.SgSteamOut, graph, c.SteamGeneratorUid != null);
            Row(shell, "Конденсатор на выхлопе турбины", c.CondenserUid != null, c.TurbineUid, NestationPortRole.TurbineExhaust, graph, c.TurbineUid != null);
            Row(shell, "Генератор на валу турбины", c.GeneratorUid != null, c.TurbineUid, NestationPortRole.TurbineShaft, graph, c.TurbineUid != null);
            Row(shell, "Питательный насос на линии конденсата", c.FeedPumpUid != null, c.CondenserUid, NestationPortRole.CondenserCondensateOut, graph, c.CondenserUid != null);
            Row(shell, "Второй контур замкнут (насос к парогенератору)", c.SecondaryClosed, c.FeedPumpUid, NestationPortRole.PumpOut, graph, c.FeedPumpUid != null);
            Row(shell, "Бассейн на выходе охлаждения конденсатора", c.PoolSeed != null, c.CondenserUid, NestationPortRole.CondenserCoolingOut, graph, c.CondenserUid != null);
            Row(shell, "Циркуляционный насос на входе охлаждения", c.CirculationPumpUid != null, c.CondenserUid, NestationPortRole.CondenserCoolingIn, graph, c.CondenserUid != null);
            Row(shell, "Контур бассейна замкнут (бассейн к насосу)", c.CoolingClosed, c.CirculationPumpUid, NestationPortRole.PumpIn, graph, c.CirculationPumpUid != null);
            shell.WriteLine($"Секций бассейна: {c.Pool.Count}");
        }

        if (!found)
            shell.WriteError("Реактор не найден.");
    }

    private static void Row(IConsoleShell shell, string name, bool ok, EntityUid? source, NestationPortRole role, NestationGraphSystem graph, bool canDescribe)
    {
        if (ok)
        {
            shell.WriteLine($"  [OK]   {name}");
            return;
        }

        if (!canDescribe || source == null)
        {
            shell.WriteLine($"  [--]   {name}: пропущено, сначала исправьте предыдущий пункт");
            return;
        }

        shell.WriteLine($"  [НЕТ]  {name}");
        shell.WriteLine($"         {graph.DescribePorts(source.Value, role)}");
    }
}

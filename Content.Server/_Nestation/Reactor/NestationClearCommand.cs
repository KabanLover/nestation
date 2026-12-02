// Nestation CC BY-NC 3.0
using Content.Server.Administration;
using Content.Shared._Nestation.Reactor;
using Content.Shared.Administration;
using Robust.Shared.Console;
using Robust.Shared.GameObjects;

namespace Content.Server._Nestation.Reactor;

[AdminCommand(AdminFlags.Mapping)]
public sealed partial class NestationClearCommand : LocalizedEntityCommands
{
    public override string Command => "nestation_clear";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (shell.Player?.AttachedEntity is not { } player)
        {
            shell.WriteError("Нужен подконтрольный персонаж.");
            return;
        }

        var grid = EntityManager.GetComponent<TransformComponent>(player).GridUid;

        if (grid == null)
        {
            shell.WriteError("Встаньте на грид.");
            return;
        }

        var victims = new HashSet<EntityUid>();
        var devices = EntityManager.EntityQueryEnumerator<NestationPortsComponent, TransformComponent>();

        while (devices.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.GridUid == grid)
                victims.Add(uid);
        }

        var pipes = EntityManager.EntityQueryEnumerator<NestationPipeComponent, TransformComponent>();

        while (pipes.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.GridUid == grid)
                victims.Add(uid);
        }

        foreach (var uid in victims)
        {
            EntityManager.DeleteEntity(uid);
        }

        shell.WriteLine($"Удалено объектов Nestation: {victims.Count}.");
    }
}

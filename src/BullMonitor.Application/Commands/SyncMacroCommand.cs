
namespace BullMonitor.Application.Commands;

public sealed record SyncMacroCommand : IRequest;

public sealed record SyncMacroHistoryCommand(int Years) : IRequest;

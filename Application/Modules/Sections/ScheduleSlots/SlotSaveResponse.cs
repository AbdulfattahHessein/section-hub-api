using Application.Common.Sections;

namespace Application.Modules.Sections.ScheduleSlots;

/// <summary>
/// What a saved slot answers with: its id, and every clash it landed in. The save itself always
/// succeeds - the warnings are what the screen shows next to the row.
/// </summary>
public sealed record SlotSaveResponse(Guid Id, List<SlotClash> Warnings);

using MakeBoldSpark.Api.Features.Members;
using Microsoft.EntityFrameworkCore;

namespace MakeBoldSpark.Api.Features.MuseumSpark;

/// <summary>Whether something was saved, and how it is in the account now.</summary>
public record PlanResult<T>(bool Saved, T Current);

/// <summary>
/// One member's trips, notes, membership cards and visits (ADR 0022). Every query is for one member. A change holds SQLite's write lock from before it
/// reads, so two devices cannot both change the same version.
/// </summary>
public class MuseumSparkPlans(MuseumSparkDbContext db, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<Plan> GetAsync(Guid me, CancellationToken ct)
    {
        // One moment for all of it
        await using var moment = await db.Database.BeginTransactionAsync(ct);
        var notes = await db.Notes.AsNoTracking().Where(n => n.MemberId == me).OrderBy(n => n.CreatedUtc).ThenBy(n => n.NoteId).ToListAsync(ct);
        var cards = await db.Cards.AsNoTracking().SingleOrDefaultAsync(c => c.MemberId == me, ct);
        var visits = await db.Visits.AsNoTracking().Where(v => v.MemberId == me).OrderByDescending(v => v.SavedUtc).ThenBy(v => v.MuseumId).ToListAsync(ct);
        return new Plan(await TripsAsync(me, null, ct), notes.ConvertAll(Show), cards?.Cards ?? [], visits.ConvertAll(Show));
    }

    public async Task<PlanResult<PlanTrip>> SaveTripAsync(Guid me, string id, TripInput input, CancellationToken ct)
    {
        PlanRules.CheckId(id);
        PlanRules.CheckTrip(input);
        await using var change = await db.Database.BeginTransactionAsync(ct);
        if ((await TripsAsync(me, id, ct)).SingleOrDefault() is { } current)
        {
            if (current.Holds(input)) return new(true, current);
            if (current.Version != input.Version) return new(false, current);
            await db.TripDays.Where(d => d.MemberId == me && d.TripId == id).ExecuteDeleteAsync(ct);
            await db.TripStops.Where(s => s.MemberId == me && s.TripId == id).ExecuteDeleteAsync(ct);
        }
        else
        {
            if (input.Version != 0) throw new MemberRefusal(StatusCodes.Status404NotFound, "This trip was deleted.");
            PlanRules.Check(await db.Trips.CountAsync(t => t.MemberId == me, ct) < PlanRules.MaxTrips, "You have 100 trips, which is the most an account keeps. Delete one first.");
            db.Trips.Add(new SavedTrip { MemberId = me, TripId = id, CreatedUtc = Now });
            await db.SaveChangesAsync(ct);
        }

        var trip = await db.Trips.SingleAsync(t => t.MemberId == me && t.TripId == id, ct);
        (trip.Name, trip.StartDate, trip.StartTown, trip.Note) = (input.Name!, input.StartDate, input.StartTown!, input.Note!);
        trip.Done = input.Done!.ConvertAll(note => note!);
        trip.Version++;
        trip.UpdatedUtc = Now;
        db.TripDays.AddRange(input.Days!.Select((day, index) => new TripDay { MemberId = me, TripId = id, Day = index + 1, NightTown = day!.NightTown! }));
        db.TripStops.AddRange(input.Stops!.Select((stop, index) => new TripStop
        {
            MemberId = me, TripId = id, Position = index, Type = stop!.Type!, MuseumId = stop.MuseumId!, MuseumName = stop.MuseumName!, Day = stop.Day, Minutes = stop.Minutes,
        }));
        await db.SaveChangesAsync(ct);
        var saved = (await TripsAsync(me, id, ct)).Single();
        await change.CommitAsync(ct);
        return new(true, saved);
    }

    public Task RemoveTripAsync(Guid me, string id, CancellationToken ct) =>
        db.Trips.Where(t => t.MemberId == me && t.TripId == id).ExecuteDeleteAsync(ct);

    public async Task<PlanResult<PlanNote>> SaveNoteAsync(Guid me, string id, NoteInput input, CancellationToken ct)
    {
        PlanRules.CheckId(id);
        PlanRules.Check(input.Version >= 0, "The version is wrong.");
        PlanRules.CheckNote(input.MuseumId, input.MuseumName, input.Kind, input.Text);
        await using var change = await db.Database.BeginTransactionAsync(ct);
        var note = await db.Notes.SingleOrDefaultAsync(n => n.MemberId == me && n.NoteId == id, ct);
        if (note is not null)
        {
            if ((note.MuseumId, note.MuseumName, note.Kind, note.Text) == (input.MuseumId, input.MuseumName, input.Kind, input.Text)) return new(true, Show(note));
            if (note.Version != input.Version) return new(false, Show(note));
        }
        else
        {
            if (input.Version != 0) throw new MemberRefusal(StatusCodes.Status404NotFound, "This note was deleted.");
            await CheckRoomAsync(me, 1, ct);
            db.Notes.Add(note = new MuseumNote { MemberId = me, NoteId = id, CreatedUtc = Now });
        }
        (note.MuseumId, note.MuseumName, note.Kind, note.Text) = (input.MuseumId!, input.MuseumName!, input.Kind!, input.Text!);
        note.Version++;
        await db.SaveChangesAsync(ct);
        await change.CommitAsync(ct);
        return new(true, Show(note));
    }

    public async Task<List<PlanNote>> AddNotesAsync(Guid me, NoteList input, CancellationToken ct)
    {
        PlanRules.Check(input.Notes is { Count: > 0 and <= PlanRules.MaxBatch } && input.Notes.All(note => note is not null), "Send 1 to 100 notes.");
        foreach (var note in input.Notes!)
        {
            PlanRules.CheckId(note!.Id);
            PlanRules.CheckNote(note.MuseumId, note.MuseumName, note.Kind, note.Text);
        }
        var ids = input.Notes.ConvertAll(note => note!.Id!);
        PlanRules.Check(ids.Distinct().Count() == ids.Count, "A note is in this list twice.");

        await using var change = await db.Database.BeginTransactionAsync(ct);
        var notes = await db.Notes.Where(n => n.MemberId == me && ids.Contains(n.NoteId)).ToDictionaryAsync(n => n.NoteId, ct);
        await CheckRoomAsync(me, ids.Count - notes.Count, ct);
        var now = Now;
        foreach (var (note, index) in input.Notes.Select((note, index) => (note!, index)))
        {
            if (notes.ContainsKey(note.Id!)) continue;
            // Each a moment later than the one before, so that they keep their order
            notes[note.Id!] = new MuseumNote
            {
                MemberId = me, NoteId = note.Id!, Version = 1, MuseumId = note.MuseumId!, MuseumName = note.MuseumName!, Kind = note.Kind!, Text = note.Text!,
                CreatedUtc = now.AddTicks(index),
            };
            db.Notes.Add(notes[note.Id!]);
        }
        await db.SaveChangesAsync(ct);
        await change.CommitAsync(ct);
        return ids.ConvertAll(id => Show(notes[id]));
    }

    public Task RemoveNoteAsync(Guid me, string id, CancellationToken ct) =>
        db.Notes.Where(n => n.MemberId == me && n.NoteId == id).ExecuteDeleteAsync(ct);

    public async Task SaveCardsAsync(Guid me, CardList input, CancellationToken ct)
    {
        var cards = PlanRules.CheckCards(input);
        await using var change = await db.Database.BeginTransactionAsync(ct);
        var saved = await db.Cards.SingleOrDefaultAsync(c => c.MemberId == me, ct);
        if (saved is null) db.Cards.Add(saved = new MemberCards { MemberId = me });
        saved.Cards = cards;
        await db.SaveChangesAsync(ct);
        await change.CommitAsync(ct);
    }

    /// <summary>A visit has no version: it is only a date, and the last one saved counts.</summary>
    public async Task<PlanVisit> SaveVisitAsync(Guid me, string museumId, VisitInput input, CancellationToken ct)
    {
        PlanRules.CheckVisit(museumId, input.MuseumName, input.VisitedOn, Now);
        await using var change = await db.Database.BeginTransactionAsync(ct);
        var visit = await db.Visits.SingleOrDefaultAsync(v => v.MemberId == me && v.MuseumId == museumId, ct);
        if (visit is null)
        {
            await CheckVisitRoomAsync(me, 1, ct);
            db.Visits.Add(visit = new Visit { MemberId = me, MuseumId = museumId });
        }
        else if ((visit.MuseumName, visit.VisitedOn) == (input.MuseumName, input.VisitedOn)) return Show(visit);
        (visit.MuseumName, visit.VisitedOn, visit.SavedUtc) = (input.MuseumName!, input.VisitedOn, Now);
        await db.SaveChangesAsync(ct);
        await change.CommitAsync(ct);
        return Show(visit);
    }

    public async Task<List<PlanVisit>> AddVisitsAsync(Guid me, VisitList input, CancellationToken ct)
    {
        PlanRules.Check(input.Visits is { Count: > 0 and <= PlanRules.MaxBatch } && input.Visits.All(visit => visit is not null), "Send 1 to 100 visits.");
        var now = Now;
        foreach (var visit in input.Visits!) PlanRules.CheckVisit(visit!.MuseumId, visit.MuseumName, visit.VisitedOn, now);
        var ids = input.Visits.ConvertAll(visit => visit!.MuseumId!);
        PlanRules.Check(ids.Distinct().Count() == ids.Count, "A museum is in this list twice.");

        await using var change = await db.Database.BeginTransactionAsync(ct);
        var visits = await db.Visits.Where(v => v.MemberId == me && ids.Contains(v.MuseumId)).ToDictionaryAsync(v => v.MuseumId, ct);
        await CheckVisitRoomAsync(me, ids.Count - visits.Count, ct);
        foreach (var (visit, index) in input.Visits.Select((visit, index) => (visit!, index)))
        {
            if (visits.ContainsKey(visit.MuseumId!)) continue;
            // Each a moment later than the one before, so that they keep their order
            visits[visit.MuseumId!] = new Visit { MemberId = me, MuseumId = visit.MuseumId!, MuseumName = visit.MuseumName!, VisitedOn = visit.VisitedOn, SavedUtc = now.AddTicks(index) };
            db.Visits.Add(visits[visit.MuseumId!]);
        }
        await db.SaveChangesAsync(ct);
        await change.CommitAsync(ct);
        return ids.ConvertAll(id => Show(visits[id]));
    }

    public Task RemoveVisitAsync(Guid me, string museumId, CancellationToken ct) =>
        db.Visits.Where(v => v.MemberId == me && v.MuseumId == museumId).ExecuteDeleteAsync(ct);

    private async Task CheckVisitRoomAsync(Guid me, int more, CancellationToken ct) =>
        PlanRules.Check(await db.Visits.CountAsync(v => v.MemberId == me, ct) + more <= PlanRules.MaxVisits, "An account keeps 2,000 visits at most.");

    private async Task CheckRoomAsync(Guid me, int more, CancellationToken ct) =>
        PlanRules.Check(await db.Notes.CountAsync(n => n.MemberId == me, ct) + more <= PlanRules.MaxNotes, "An account keeps 2,000 notes at most. Delete some first.");

    /// <summary>All trips of the member, the newest first, or only the one with this ID.</summary>
    private async Task<List<PlanTrip>> TripsAsync(Guid me, string? id, CancellationToken ct)
    {
        var trips = await db.Trips.AsNoTracking().Where(t => t.MemberId == me && (id == null || t.TripId == id)).OrderByDescending(t => t.CreatedUtc).ThenBy(t => t.TripId).ToListAsync(ct);
        var days = (await db.TripDays.AsNoTracking().Where(d => d.MemberId == me && (id == null || d.TripId == id)).OrderBy(d => d.Day).ToListAsync(ct)).ToLookup(d => d.TripId);
        var stops = (await db.TripStops.AsNoTracking().Where(s => s.MemberId == me && (id == null || s.TripId == id)).OrderBy(s => s.Position).ToListAsync(ct)).ToLookup(s => s.TripId);
        return trips.ConvertAll(t => new PlanTrip(t.TripId, t.Version, PlanRules.Format, t.Name, t.StartDate, t.StartTown,
            [.. days[t.TripId].Select(d => new PlanDay(d.NightTown))], t.Note,
            [.. stops[t.TripId].Select(s => new PlanStop(s.Type, s.MuseumId, s.MuseumName, s.Day, s.Minutes))], t.Done, t.UpdatedUtc));
    }

    private static PlanVisit Show(Visit visit) => new(visit.MuseumId, visit.MuseumName, visit.VisitedOn, visit.SavedUtc);
    private static PlanNote Show(MuseumNote note) => new(note.NoteId, note.Version, note.MuseumId, note.MuseumName, note.Kind, note.Text);
}

using System.Linq.Expressions;
using MakeBoldSpark.Api.Features.ArrowSparkReactions;
using Microsoft.EntityFrameworkCore;

namespace MakeBoldSpark.Api.Features.SupportSpark;

/// <summary>Updates, replies, pictures, supporters and reports, always from one member's point of view.</summary>
public class SupportSparkService(SupportSparkDbContext db, TimeProvider clock)
{
    public const int MaxImageBytes = 5 * 1024 * 1024;
    private const int MaxImagesPerMessage = 5;
    private const int MaxImagesPerMember = 500;
    private const string TextRule = "Write a message of up to 10,000 characters.";

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    // The one rule for who can read an update: its owner, and people who accepted the owner's invitation.
    private Expression<Func<SupportSparkConversation, bool>> VisibleTo(Guid me) => c => c.MemberId == me
        || db.Supporters.Any(s => s.MemberId == c.MemberId && s.SupporterId == me && s.Status == SupporterStatus.Accepted);

    // ---- Updates and replies ----

    public Task<List<ConversationResponse>> ConversationsAsync(Guid me, CancellationToken ct) =>
        ReadAsync(db.Conversations.Where(VisibleTo(me)), ct);

    public async Task<ConversationResponse> ConversationAsync(Guid me, int id, CancellationToken ct) =>
        (await ReadAsync(db.Conversations.Where(VisibleTo(me)).Where(c => c.Id == id), ct)).SingleOrDefault() ?? throw SupportSparkRefusal.NotFound();

    public async Task<ConversationResponse> CreateAsync(Guid me, ConversationWrite input, CancellationToken ct)
    {
        var conversation = new SupportSparkConversation
        {
            MemberId = me, Title = SupportSparkText.Required(input.Title, 200, "Write a title of up to 200 characters."), CreatedUtc = Now,
        };
        var opening = new SupportSparkMessage
        {
            AuthorId = me, Content = SupportSparkText.Required(input.InitialMessage, 10_000, TextRule), IsOpening = true, CreatedUtc = Now,
        };
        conversation.Messages.Add(opening);
        await AttachAsync(me, opening, input.ImageIds, ct);
        db.Conversations.Add(conversation);
        await db.SaveChangesAsync(ct);
        return await ConversationAsync(me, conversation.Id, ct);
    }

    public async Task<ConversationResponse> ReplyAsync(Guid me, int id, MessageWrite input, CancellationToken ct)
    {
        var ownerId = await db.Conversations.Where(VisibleTo(me)).Where(c => c.Id == id).Select(c => (Guid?)c.MemberId).SingleOrDefaultAsync(ct)
            ?? throw SupportSparkRefusal.NotFound();
        var hasImages = input.ImageIds is { Length: > 0 };
        if (hasImages && ownerId != me) throw SupportSparkRefusal.Invalid("Only the person sharing the update can add pictures.");
        var message = new SupportSparkMessage
        {
            ConversationId = id, AuthorId = me, CreatedUtc = Now,
            Content = hasImages ? SupportSparkText.Optional(input.Content, 10_000, TextRule) ?? "" : SupportSparkText.Required(input.Content, 10_000, TextRule),
        };
        await AttachAsync(me, message, input.ImageIds, ct);
        db.Messages.Add(message);
        await db.SaveChangesAsync(ct);
        return await ConversationAsync(me, id, ct);
    }

    public async Task DeleteConversationAsync(Guid me, int id, CancellationToken ct)
    {
        if (await db.Conversations.Where(c => c.Id == id && c.MemberId == me).ExecuteDeleteAsync(ct) == 0) throw SupportSparkRefusal.NotFound();
    }

    public async Task DeleteMessageAsync(Guid me, int id, Guid messageId, CancellationToken ct)
    {
        var message = await VisibleMessageAsync(me, id, messageId, ct);
        if (message.AuthorId != me && message.Conversation.MemberId != me) throw SupportSparkRefusal.NotFound();
        if (message.IsOpening) throw SupportSparkRefusal.Invalid("To remove this, delete the whole update.");
        await db.Messages.Where(m => m.Id == messageId).ExecuteDeleteAsync(ct);
    }

    public async Task ReportAsync(Guid me, int id, Guid messageId, ReportWrite input, CancellationToken ct)
    {
        var reason = SupportSparkText.Required(input.Reason, 1000, "Tell us what is wrong, in up to 1,000 characters.");
        var message = await VisibleMessageAsync(me, id, messageId, ct);
        var reporter = await db.Members.SingleAsync(m => m.Id == me, ct);
        db.Reports.Add(new SupportSparkReport
        {
            ReporterId = me, ReporterName = reporter.DisplayName, MessageId = message.Id, AuthorId = message.AuthorId,
            AuthorName = message.Author.DisplayName, Pictures = await db.Images.CountAsync(i => i.MessageId == message.Id, ct), Reason = reason, CreatedUtc = Now,
            Text = message.IsOpening ? $"{message.Conversation.Title}\n\n{message.Content}" : message.Content,
        });
        await db.SaveChangesAsync(ct);
    }

    private async Task<SupportSparkMessage> VisibleMessageAsync(Guid me, int id, Guid messageId, CancellationToken ct)
    {
        if (!await db.Conversations.Where(VisibleTo(me)).AnyAsync(c => c.Id == id, ct)) throw SupportSparkRefusal.NotFound();
        return await db.Messages.AsNoTracking().Include(m => m.Conversation).Include(m => m.Author)
            .SingleOrDefaultAsync(m => m.Id == messageId && m.ConversationId == id, ct) ?? throw SupportSparkRefusal.NotFound();
    }

    private static async Task<List<ConversationResponse>> ReadAsync(IQueryable<SupportSparkConversation> query, CancellationToken ct)
    {
        // Selects picture ids only; the pictures themselves are large.
        var rows = await query.AsNoTracking().OrderByDescending(c => c.CreatedUtc).ThenByDescending(c => c.Id).AsSplitQuery().Select(c => new
        {
            c.Id, c.MemberId, c.Member.FirstName, c.Member.LastName, c.Title, c.CreatedUtc,
            Messages = c.Messages.OrderByDescending(m => m.IsOpening).ThenBy(m => m.CreatedUtc).Select(m => new
            {
                m.Id, m.AuthorId, m.Author.FirstName, m.Author.LastName, m.Content, m.CreatedUtc,
                Images = m.Images.OrderBy(i => i.Position).Select(i => i.Id).ToList(),
            }).ToList(),
        }).ToListAsync(ct);
        return [.. rows.Select(c => new ConversationResponse(c.Id, c.MemberId, Name(c.FirstName, c.LastName), c.Title, c.CreatedUtc,
            new([.. c.Messages.Select(m => new MessageResponse(m.Id, m.AuthorId, Name(m.FirstName, m.LastName), m.Content, m.CreatedUtc,
                [.. m.Images.Select(ImageUrl)]))])))];
    }

    // ---- Pictures ----

    public async Task<ImageResponse> UploadAsync(Guid me, Stream body, CancellationToken ct)
    {
        var data = await BoundedRequestBody.ReadAsync(body, MaxImageBytes, ct)
            ?? throw new SupportSparkRefusal(StatusCodes.Status413PayloadTooLarge, "Pictures can be up to 5 MB.");
        var contentType = ImageType(data)
            ?? throw new SupportSparkRefusal(StatusCodes.Status415UnsupportedMediaType, "Only JPEG, PNG, GIF and WebP pictures are allowed.");
        var yesterday = Now.AddDays(-1);
        await db.Images.Where(i => i.MessageId == null && i.CreatedUtc < yesterday).ExecuteDeleteAsync(ct);
        if (await db.Images.CountAsync(i => i.OwnerId == me, ct) >= MaxImagesPerMember)
            throw SupportSparkRefusal.Conflict("You have reached the picture limit. Delete an older update with pictures to add more.");
        var image = new SupportSparkImage { OwnerId = me, ContentType = contentType, Data = data, CreatedUtc = Now };
        db.Images.Add(image);
        await db.SaveChangesAsync(ct);
        return new(image.Id, ImageUrl(image.Id));
    }

    public async Task<(byte[] Data, string ContentType)> ImageAsync(Guid me, Guid id, CancellationToken ct)
    {
        var image = await db.Images.AsNoTracking().Where(i => i.Id == id)
            .Select(i => new { i.OwnerId, ConversationId = i.Message == null ? (int?)null : i.Message.ConversationId, i.ContentType }).SingleOrDefaultAsync(ct);
        var allowed = image is not null && (image.OwnerId == me || (image.ConversationId is { } conversation
            && await db.Conversations.Where(VisibleTo(me)).AnyAsync(c => c.Id == conversation, ct)));
        if (!allowed) throw SupportSparkRefusal.NotFound();
        return (await db.Images.Where(i => i.Id == id).Select(i => i.Data).SingleAsync(ct), image!.ContentType);
    }

    private async Task AttachAsync(Guid me, SupportSparkMessage message, Guid[]? imageIds, CancellationToken ct)
    {
        if (imageIds is not { Length: > 0 }) return;
        if (imageIds.Length > MaxImagesPerMessage) throw SupportSparkRefusal.Invalid($"Add up to {MaxImagesPerMessage} pictures.");
        var images = await db.Images.Where(i => imageIds.Contains(i.Id) && i.OwnerId == me && i.MessageId == null).ToListAsync(ct);
        if (images.Count != imageIds.Length) throw SupportSparkRefusal.Invalid("A picture is no longer available. Please add it again.");
        foreach (var image in images)
        {
            image.Message = message;
            image.Position = Array.IndexOf(imageIds, image.Id);
        }
    }

    /// <summary>Decides from the content; the name and type a browser sends can be anything.</summary>
    private static string? ImageType(ReadOnlySpan<byte> data) => data switch
    {
        [0xFF, 0xD8, 0xFF, ..] => "image/jpeg",
        [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, ..] => "image/png",
        [(byte)'G', (byte)'I', (byte)'F', (byte)'8', (byte)'7' or (byte)'9', (byte)'a', ..] => "image/gif",
        [(byte)'R', (byte)'I', (byte)'F', (byte)'F', _, _, _, _, (byte)'W', (byte)'E', (byte)'B', (byte)'P', ..] => "image/webp",
        _ => null,
    };

    private static string ImageUrl(Guid id) => $"{SupportSparkSetup.MemberRoute}/images/{id}";

    // ---- Supporters ----

    public async Task<SupporterLists> SupportersAsync(Guid me, CancellationToken ct)
    {
        var email = await db.Members.Where(m => m.Id == me).Select(m => m.NormalizedEmail).SingleAsync(ct);
        var rows = await db.Supporters.AsNoTracking().Include(s => s.Member).Include(s => s.Supporter)
            .Where(s => s.MemberId == me || s.NormalizedEmail == email).OrderBy(s => s.CreatedUtc).ToListAsync(ct);
        return new([.. rows.Where(s => s.MemberId == me).Select(ForMember)], [.. rows.Where(s => s.MemberId != me).Select(ForSupporter)]);
    }

    public async Task<SupporterResponse> InviteAsync(Guid me, InvitationWrite input, CancellationToken ct)
    {
        var email = SupportSparkAccounts.Email(input.Email);
        var normalized = SupportSparkAccounts.Normalize(email);
        if (await db.Members.AnyAsync(m => m.Id == me && m.NormalizedEmail == normalized, ct)) throw SupportSparkRefusal.Invalid("You cannot invite yourself.");
        if (await db.Supporters.AnyAsync(s => s.MemberId == me && s.NormalizedEmail == normalized, ct))
            throw SupportSparkRefusal.Conflict("You have already invited this person.");
        var invitation = new SupportSparkSupporter { MemberId = me, Email = email, NormalizedEmail = normalized, CreatedUtc = Now };
        db.Supporters.Add(invitation);
        await db.SaveChangesAsync(ct);
        return ForMember(invitation);
    }

    public async Task<SupporterResponse> AnswerAsync(Guid me, int id, InvitationAnswer input, CancellationToken ct)
    {
        var status = input.Status switch
        {
            "accepted" => SupporterStatus.Accepted, "rejected" => SupporterStatus.Rejected,
            _ => throw SupportSparkRefusal.Invalid("Choose accepted or rejected."),
        };
        var email = await db.Members.Where(m => m.Id == me).Select(m => m.NormalizedEmail).SingleAsync(ct);
        var invitation = await db.Supporters.Include(s => s.Member).SingleOrDefaultAsync(s => s.Id == id && s.NormalizedEmail == email && s.MemberId != me, ct)
            ?? throw SupportSparkRefusal.NotFound();
        invitation.Status = status;
        invitation.SupporterId = me;
        await db.SaveChangesAsync(ct);
        return ForSupporter(invitation);
    }

    public async Task RemoveSupporterAsync(Guid me, int id, CancellationToken ct)
    {
        var supporter = await db.Supporters.SingleOrDefaultAsync(s => s.Id == id && (s.MemberId == me || s.SupporterId == me), ct)
            ?? throw SupportSparkRefusal.NotFound();
        if (supporter.MemberId != me) supporter.Status = SupporterStatus.Rejected;
        // Removing a declined invitation would let the member send it again and again.
        else if (supporter.Status == SupporterStatus.Rejected) throw SupportSparkRefusal.Conflict("This person declined. Only they can change that.");
        else db.Supporters.Remove(supporter);
        await db.SaveChangesAsync(ct);
    }

    private static SupporterResponse ForMember(SupportSparkSupporter s) =>
        new(s.Id, s.MemberId, s.Status == SupporterStatus.Accepted ? $"{s.SupporterId}" : "", Lower(s.Status), s.CreatedUtc)
        { SupporterEmail = s.Email, SupporterName = s.Status == SupporterStatus.Accepted ? s.Supporter?.DisplayName : null };

    private static SupporterResponse ForSupporter(SupportSparkSupporter s) => new(s.Id, s.MemberId, $"{s.SupporterId}", Lower(s.Status), s.CreatedUtc)
        { MemberName = s.Member.DisplayName, MemberEmail = s.Member.Email };

    private static string Lower(SupporterStatus status) => status.ToString().ToLowerInvariant();
    private static string Name(string first, string? last) => $"{first} {last}".Trim();
}

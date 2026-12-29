using PromptSpark.Domain.Service;

namespace MakeBoldSpark.Api.Features.Llm;

/// <summary>
/// One process-wide budget shared by REST and SDK calls through the provider client. Conversation calls have
/// a smaller daily limit inside the overall one, so character chats cannot use up every site's requests.
/// </summary>
public sealed class ProviderExecutionBudget(IConfiguration configuration, TimeProvider clock)
{
    private readonly SemaphoreSlim concurrent = new(2, 2);
    private readonly object sync = new();
    private DateOnly day;
    private int requests;
    private int conversations;

    public async Task<IDisposable> EnterAsync(CancellationToken ct, bool conversation = false)
    {
        if (!configuration.GetValue<bool>("Llm:Enabled"))
            throw new InvalidOperationException("Model execution is disabled.");
        if (!await concurrent.WaitAsync(0, ct))
            throw new ProviderBudgetExceededException("The chat service is busy. Please try again in a moment.");
        lock (sync)
        {
            var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
            if (day != today) { day = today; requests = 0; conversations = 0; }
            var limit = Math.Clamp(configuration.GetValue("Llm:DailyRequestLimit", 200), 1, 10000);
            var conversationLimit = Math.Clamp(configuration.GetValue("Llm:DailyConversationLimit", 20), 0, 10000);
            if (requests >= limit || conversation && conversations >= conversationLimit)
            {
                concurrent.Release();
                throw new ProviderBudgetExceededException("Today's chat limit has been reached. Please try again tomorrow.");
            }
            requests++;
            if (conversation) conversations++;
        }
        return new Lease(concurrent);
    }

    private sealed class Lease(SemaphoreSlim semaphore) : IDisposable
    {
        private int disposed;
        public void Dispose() { if (Interlocked.Exchange(ref disposed, 1) == 0) semaphore.Release(); }
    }
}

public sealed class ProviderExecutionHandler(ProviderExecutionBudget budget, bool conversation = false) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var lease = await budget.EnterAsync(ct, conversation);
        try
        {
            var response = await base.SendAsync(request, ct);
            response.Content = new BudgetedContent(response.Content, lease);
            return response;
        }
        catch { lease.Dispose(); throw; }
    }

    // The OpenAI SDK reads the body but does not dispose the response, so the slot is also
    // returned when the body ends, fails or is closed. The lease is safe to dispose repeatedly.
    private sealed class BudgetedContent : HttpContent
    {
        private readonly HttpContent content;
        private readonly IDisposable lease;
        public BudgetedContent(HttpContent content, IDisposable lease)
        {
            this.content = content;
            this.lease = lease;
            foreach (var header in content.Headers) Headers.TryAddWithoutValidation(header.Key, header.Value);
        }
        protected override async Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context)
        { try { await content.CopyToAsync(stream); } finally { lease.Dispose(); } }
        protected override async Task<Stream> CreateContentReadStreamAsync()
        {
            try { return new BudgetedStream(await content.ReadAsStreamAsync(), lease); }
            catch { lease.Dispose(); throw; }
        }
        protected override bool TryComputeLength(out long length)
        { length = content.Headers.ContentLength ?? 0; return content.Headers.ContentLength.HasValue; }
        protected override void Dispose(bool disposing)
        {
            if (disposing) { try { content.Dispose(); } finally { lease.Dispose(); } }
            base.Dispose(disposing);
        }
    }

    private sealed class BudgetedStream(Stream inner, IDisposable lease) : Stream
    {
        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));
        public override int Read(Span<byte> buffer)
        {
            try { return Observe(inner.Read(buffer), buffer.Length); }
            catch { lease.Dispose(); throw; }
        }
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct) =>
            ReadAsync(buffer.AsMemory(offset, count), ct).AsTask();
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            try { return Observe(await inner.ReadAsync(buffer, ct), buffer.Length); }
            catch { lease.Dispose(); throw; }
        }
        private int Observe(int read, int requested)
        {
            if (read == 0 && requested > 0) lease.Dispose();
            return read;
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing)
        {
            if (disposing) { try { inner.Dispose(); } finally { lease.Dispose(); } }
            base.Dispose(disposing);
        }
    }
}

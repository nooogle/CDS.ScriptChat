namespace CDS.ScriptChat.Core.Tests;

/// <summary>A keychain in memory that can be told to fail, and that keeps the buffers it was given.</summary>
internal sealed class FakeKeychain : IKeychain
{
    public Dictionary<(string Service, string Account), byte[]> Items { get; } = [];

    public List<string> Labels { get; } = [];

    /// <summary>Gets every buffer that passed between the store and this, for checking they are cleared.</summary>
    public List<byte[]> Buffers { get; } = [];

    public int AddStatus { get; set; }

    public int ReadStatus { get; set; }

    public int DeleteStatus { get; set; }

    public int Add(string service, string account, string label, byte[] secret)
    {
        Buffers.Add(secret);
        Labels.Add(label);
        if (AddStatus != 0)
        {
            return AddStatus;
        }

        // errSecDuplicateItem
        return Items.TryAdd((service, account), [.. secret]) ? 0 : -25299;
    }

    public int Read(string service, string account, out byte[] secret)
    {
        secret = [];
        if (ReadStatus != 0)
        {
            return ReadStatus;
        }

        if (!Items.TryGetValue((service, account), out var stored))
        {
            return KeychainStatus.ItemNotFound;
        }

        secret = [.. stored];
        Buffers.Add(secret);
        return 0;
    }

    public int Delete(string service, string account)
    {
        if (DeleteStatus != 0)
        {
            return DeleteStatus;
        }

        return Items.Remove((service, account)) ? 0 : KeychainStatus.ItemNotFound;
    }
}

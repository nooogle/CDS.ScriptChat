namespace CDS.ScriptChat.TestHost;

/// <summary>Which canned conversation the test host starts with.</summary>
public enum DemoConversation
{
    /// <summary>None: the user enters a key and has a real one.</summary>
    None,

    /// <summary>A reply with prose and a table.</summary>
    Markdown,

    /// <summary>A proposed edit, waiting to be accepted or rejected.</summary>
    Patch,
}

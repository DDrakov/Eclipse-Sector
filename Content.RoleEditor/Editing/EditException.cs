#nullable enable
using System;

namespace Content.RoleEditor.Editing;

/// <summary>
/// An edit the tool can't make safely. The message is shown to the developer and nothing is changed.
/// </summary>
public sealed class EditException(string message) : Exception(message);

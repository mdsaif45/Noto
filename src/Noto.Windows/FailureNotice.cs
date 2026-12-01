using System.Diagnostics;
using System.Globalization;
using Noto.Core.Storage;

namespace Noto;

/// <summary>
/// The one sentence a storage failure shows the user: what could not be done, once, in the product's words.
/// </summary>
/// <remarks>
/// A <see cref="StorageException"/>'s message is written for the log: it already starts "Could not ..." and may name
/// an id, so it is never shown. The cause (the <see cref="StorageFailure"/> and the message) goes to the trace instead,
/// the channel the validation harness reads, never note content (the infrastructure keeps content out of its messages).
/// </remarks>
internal static class FailureNotice
{
    /// <summary>
    /// "Could not <paramref name="what"/>." and the cause traced. <paramref name="what"/> is the verb and the thing,
    /// "read the folders" or "move the note".
    /// </summary>
    internal static string Could(string what, StorageException failure)
    {
        Trace.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Noto.Storage failed what=\"{what}\" reason={failure.Reason} message=\"{failure.Message}\""));
        return $"Could not {what}.";
    }
}

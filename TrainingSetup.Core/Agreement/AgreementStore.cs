#region Using Directives
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
#endregion

namespace TrainingSetup.Core.Agreement;

/// <summary>
/// Keeps the learner's acceptance of the license and responsibilities text. The acceptance records a hash of the text, so the
/// learner is asked again only when the text changes.
/// </summary>
public sealed class AgreementStore
{
    #region Constants
    private const string FileName = "agreement.json";
    #endregion

    #region Fields
    private readonly string _path;
    #endregion

    #region Constructors
    /// <summary>
    /// Creates a store that keeps its record in the given folder.
    /// </summary>
    /// <param name="folder">The folder for the record.</param>
    public AgreementStore(string folder)
    {
        _path = Path.Combine(folder, FileName);
    }
    #endregion

    #region Properties
    /// <summary>
    /// The folder the utility uses by default, under the user's local application data.
    /// </summary>
    public static string DefaultFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TrainingSetup");
    #endregion

    #region Public Methods
    /// <summary>
    /// Returns the SHA-256 hash of the text, as hexadecimal.
    /// </summary>
    /// <param name="text">The text to hash.</param>
    public static string HashText(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    /// <summary>
    /// Returns true when the learner has accepted this version of the text. A missing or unreadable record counts as not accepted.
    /// </summary>
    /// <param name="textHash">The hash of the text to check, from <see cref="HashText"/>.</param>
    public bool IsAccepted(string textHash)
    {
        try
        {
            if (!File.Exists(_path))
            {
                return false;
            }

            var record = JsonSerializer.Deserialize<AgreementRecord>(File.ReadAllText(_path));
            return record is not null && record.TextHash == textHash;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Records that the learner accepted this version of the text.
    /// </summary>
    /// <param name="textHash">The hash of the accepted text, from <see cref="HashText"/>.</param>
    /// <param name="acceptedAt">When the learner accepted it.</param>
    public void Accept(string textHash, DateTimeOffset acceptedAt)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var record = new AgreementRecord { TextHash = textHash, AcceptedAt = acceptedAt };
        File.WriteAllText(_path, JsonSerializer.Serialize(record, new JsonSerializerOptions { WriteIndented = true }));
    }
    #endregion

    #region Nested Types
    /// <summary>
    /// The saved record: the hash of the accepted text and when it was accepted.
    /// </summary>
    public sealed class AgreementRecord
    {
        /// <summary>
        /// The hash of the accepted text.
        /// </summary>
        public string TextHash { get; set; } = string.Empty;

        /// <summary>
        /// When the learner accepted the text.
        /// </summary>
        public DateTimeOffset AcceptedAt { get; set; }
    }
    #endregion
}

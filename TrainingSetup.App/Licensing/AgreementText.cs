#region Using Directives
using TrainingSetup.Core.Agreement;
#endregion

namespace TrainingSetup.App.Licensing;

/// <summary>
/// The license and responsibilities text, copied from the License and Support and DataBank Responsibilities for Custom Code sections
/// of the training shared resources README. Lines starting with "* " are bullets. A change to these lines asks the learner to agree again.
/// </summary>
public static class AgreementText
{
    #region Properties
    /// <summary>
    /// The lines of the text, in order.
    /// </summary>
    public static IReadOnlyList<string> Lines { get; } =
    [
        "License and Support",
        "These repositories are provided under the MIT License. You are free to use, copy, modify, merge, publish, distribute, sublicense, and/or sell the materials in this repository, subject to the terms of that license.",
        "These repositories are provided for training and reference purposes only. DataBank IMX does not provide warranties, guarantees, maintenance, troubleshooting, implementation assistance, or technical support for this code or its use. Use it in any way permitted by the MIT License, but you are responsible for evaluating, adapting, testing, and supporting any use of it in your own environment.",
        "DataBank Responsibilities for Custom Code",
        "All DataBank employees - including those working with AI-assisted tools - are bound by the Development Rules of Engagement, published as the development-rules-of-engagement.pdf. That document defines the rules for quoting, approving, developing, reviewing, scanning, storing, and delivering custom code for client work.",
        "Key obligations that apply to everyone on every custom code engagement:",
        "* You own the code you deliver. This applies equally to hand-written code, AI-assisted code, and AI-generated code. \"The AI wrote it\" is not an acceptable explanation for a production issue, a failed review, a security finding, or a support problem.",
        "* Code must be reviewed before delivery. Review is interactive and must confirm that the code works, meets DataBank standards, is maintainable, and that the developer understands it well enough to explain, debug, and maintain it. Polished or well-formatted output - including AI-generated output - is not evidence of correctness.",
        "* Code must be in source control before delivery. All custom code must be committed to the appropriate DataBank GitHub Enterprise repository before it is delivered to a client, regardless of whether the client receives source code, compiled binaries, or deployed functionality.",
        "* CI scanning must pass before delivery. Required checks are the standards policy scan, SonarQube, and Snyk. A passing local build is not a substitute.",
        "* All third-party dependencies must be license-vetted. The license must permit closed-source commercial use. Copyleft or unclear licensing must be escalated before use. Dependencies must not be added simply because an AI tool suggested them.",
        "* Only approved AI tools may be used. Use only IT-approved tools through company accounts. All data entered into AI systems is subject to the DataBank AI Acceptable Use Policy and must be treated as confidential by default.",
        "* Custom code is billable work. Code must be tied to an approved quote or engagement before commitment or delivery. Development quotes require approval from the Development Director or delegated development leadership before being sent externally.",
        "* Exceptions require explicit approval. Time pressure alone is not a reason to bypass quote approval, source control, review, or CI scanning.",
    ];

    /// <summary>
    /// The hash of the text. A saved acceptance with a different hash is not accepted.
    /// </summary>
    public static string Hash => AgreementStore.HashText(string.Join("\n", Lines));
    #endregion

    #region Public Methods
    /// <summary>
    /// Returns true for the two section headings, which are shown in bold.
    /// </summary>
    /// <param name="line">The line to check.</param>
    public static bool IsHeading(string line) =>
        line is "License and Support" or "DataBank Responsibilities for Custom Code";

    /// <summary>
    /// Returns true for a bullet line, which starts with "* ".
    /// </summary>
    /// <param name="line">The line to check.</param>
    public static bool IsBullet(string line) => line.StartsWith("* ", StringComparison.Ordinal);

    /// <summary>
    /// Returns the text of a bullet line, without its "* " marker.
    /// </summary>
    /// <param name="line">A bullet line.</param>
    public static string BulletText(string line) => line[2..];
    #endregion
}

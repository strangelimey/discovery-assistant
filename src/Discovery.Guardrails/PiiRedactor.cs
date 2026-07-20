using System.Text.RegularExpressions;

namespace Discovery.Guardrails;

/// <summary>
/// Which categories get redacted is a per-matter POLICY decision. Defaults
/// protect high-sensitivity identifiers that are rarely evidentiary. Email
/// addresses and phone numbers are OFF by default deliberately: in an email
/// corpus they are the evidence - who told whom is what a reviewer is here
/// to find out.
/// </summary>
public sealed record PiiRedactionOptions
{
	public bool RedactSsn { get; init; } = true;
	public bool RedactCreditCard { get; init; } = true;
	public bool RedactPhone { get; init; } = false;
	public bool RedactEmail { get; init; } = false;
}

/// <summary>
/// Guardrail: PII redaction before text leaves for a third-party model API.
/// The reviewer is authorised to see the documents; the API provider is not
/// a party to the matter. Applied at the model ports (chat + embeddings), so
/// every outbound path is covered. Replacements are typed placeholders, so
/// redacted text remains readable in prompts.
/// </summary>
public sealed partial class PiiRedactor(PiiRedactionOptions? options = null)
{
	private readonly PiiRedactionOptions options = options ?? new PiiRedactionOptions();

	[GeneratedRegex(@"\b\d{3}-\d{2}-\d{4}\b")]
	private static partial Regex SsnRegex();

	// Candidate card numbers: 13-19 digits, optionally space/dash separated.
	// A match is only redacted if it passes the Luhn checksum - that is what
	// keeps case numbers, timestamps, and IDs out of the blast radius.
	[GeneratedRegex(@"\b\d(?:[ -]?\d){12,18}\b")]
	private static partial Regex CardCandidateRegex();

	// US-style phones incl. the 713/853-5984 form common in older corpora.
	[GeneratedRegex(@"\(?\b\d{3}\)?[-./ ]\s?\d{3}[-. ]\d{4}\b")]
	private static partial Regex PhoneRegex();

	[GeneratedRegex(@"\b[\w.+-]+@[\w-]+(?:\.[\w-]+)+\b")]
	private static partial Regex EmailRegex();

	public string Redact(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return text;
		}

		if (options.RedactSsn)
		{
			text = SsnRegex().Replace(text, "[REDACTED:SSN]");
		}

		if (options.RedactCreditCard)
		{
			text = CardCandidateRegex().Replace(text, match =>
			{
				var digits = match.Value.Where(char.IsDigit).ToArray();
				return PassesLuhn(digits) ? "[REDACTED:CARD]" : match.Value;
			});
		}

		if (options.RedactPhone)
		{
			text = PhoneRegex().Replace(text, "[REDACTED:PHONE]");
		}

		if (options.RedactEmail)
		{
			text = EmailRegex().Replace(text, "[REDACTED:EMAIL]");
		}

		return text;
	}

	/// <summary>
	/// Luhn checksum - every real payment card number satisfies it; almost
	/// no incidental digit run does. Doubles every second digit from the
	/// right (subtracting 9 when that exceeds 9); the total must divide by 10.
	/// </summary>
	private static bool PassesLuhn(char[] digits)
	{
		var sum = 0;
		var doubleIt = false;
		for (var i = digits.Length - 1; i >= 0; i--)
		{
			var d = digits[i] - '0';
			if (doubleIt)
			{
				d *= 2;
				if (d > 9)
				{
					d -= 9;
				}
			}
			sum += d;
			doubleIt = !doubleIt;
		}
		return sum % 10 == 0;
	}
}

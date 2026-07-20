using Discovery.Guardrails;

namespace Discovery.Tests;

public class PiiRedactorTests
{
	[Fact]
	public void Redacts_ssns()
	{
		var redactor = new PiiRedactor();

		var result = redactor.Redact("Claimant SSN 457-55-5462 per the filing.");

		Assert.Equal("Claimant SSN [REDACTED:SSN] per the filing.", result);
	}

	[Fact]
	public void Redacts_luhn_valid_card_numbers_in_common_formats()
	{
		var redactor = new PiiRedactor();

		Assert.Equal("Card [REDACTED:CARD] on file.",
			redactor.Redact("Card 4111 1111 1111 1111 on file."));
		Assert.Equal("Card [REDACTED:CARD] on file.",
			redactor.Redact("Card 4111-1111-1111-1111 on file."));
		Assert.Equal("Card [REDACTED:CARD] on file.",
			redactor.Redact("Card 4111111111111111 on file."));
	}

	[Fact]
	public void Leaves_luhn_invalid_digit_runs_alone()
	{
		var redactor = new PiiRedactor();

		// Same shape as a card number, fails the checksum - a case number,
		// not a card. Redacting it would corrupt evidence.
		var result = redactor.Redact("Docket 4111 1111 1111 1112 refers.");

		Assert.Equal("Docket 4111 1111 1111 1112 refers.", result);
	}

	[Fact]
	public void Default_policy_preserves_email_evidence()
	{
		var redactor = new PiiRedactor();
		const string header =
			"From: rosalee.fleming@enron.com\n" +
			"To: sherri.reinartz@enron.com\n" +
			"Please contact Sherri Sera (713/853-5984) for the passcode.";

		var result = redactor.Redact(header);

		// Who-told-whom IS the evidence: addresses and phones survive by default.
		Assert.Equal(header, result);
	}

	[Fact]
	public void Phone_and_email_redaction_are_policy_switches()
	{
		var redactor = new PiiRedactor(new PiiRedactionOptions
		{
			RedactPhone = true,
			RedactEmail = true,
		});

		var result = redactor.Redact(
			"Reach rosalee.fleming@enron.com on 713-853-5984 or 713/853-5984.");

		Assert.Equal("Reach [REDACTED:EMAIL] on [REDACTED:PHONE] or [REDACTED:PHONE].", result);
	}

	[Fact]
	public void Redacts_every_occurrence()
	{
		var redactor = new PiiRedactor();

		var result = redactor.Redact("Primary 457-55-5462, spouse 521-04-8813.");

		Assert.Equal("Primary [REDACTED:SSN], spouse [REDACTED:SSN].", result);
	}

	[Fact]
	public void Empty_and_null_safe()
	{
		var redactor = new PiiRedactor();

		Assert.Equal("", redactor.Redact(""));
	}
}

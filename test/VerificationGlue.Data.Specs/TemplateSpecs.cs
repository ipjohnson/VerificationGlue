using System.Text.RegularExpressions;

namespace VerificationGlue.Data.Specs;

public class TemplateSpecs
{
    [VerifyTest]
    public void Fill_replaces_each_hash_with_a_digit_and_each_question_mark_with_a_letter_from_left_to_right()
    {
        Template template = "?# #?-x";

        var filled = template.Fill(GenerateSource.Replay([1, 2, 3, 25]));

        Assert.Equal("B2 3Z-x", filled);
        Assert.Equal("?# #?-x", template.ToString());
    }

    [VerifyTest]
    public void A_draw_of_0_gives_0_and_A()
    {
        Assert.Equal("(000) 555-0100 A", new Template("(###) 555-01## ?").Fill(GenerateSource.Replay([])));
    }

    [VerifyTest]
    public void A_seeded_fill_keeps_the_shape_of_the_pattern()
    {
        var source = new GenerateSource(81723);

        for (var i = 0; i < 100; i++)
        {
            Assert.Matches(new Regex(@"^\(\d{3}\) 555-01\d{2} [A-Z]$"), new Template("(###) 555-01## ?").Fill(source));
        }

        Assert.Equal(600, source.Choices.Count);
    }
}

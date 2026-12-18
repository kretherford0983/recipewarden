using Microsoft.EntityFrameworkCore;
using RecipeWarden.Infrastructure.Settings;

namespace RecipeWarden.Infrastructure.Tests;

/// <summary>BR-141, ADR 0066 (#73): the one-time review after the upgrade lists recipes once and changes nothing.</summary>
[Trait("Req", "BR-141")]
public sealed class BR_141_StepReviewServiceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private const string PepperSteak =
        "Pepper Steak\nGather all ingredients.\nSear the beef strips until browned.\nCover and cook on High for 3 to 4 hours.\n" +
        "Rice\nRinse rice\nSet on High Pressure for 3 Minutes";

    [Fact]
    [Trait("Req", "AC-157")]
    public async Task The_first_run_lists_recipes_with_a_name_saved_as_a_step_and_changes_nothing()
    {
        await using var s = await RecipeTestScope.CreateAsync();
        var steak = await s.AddAsync("Pepper Steak With Rice", steps: PepperSteak);
        await s.AddAsync("Plain Toast", steps: "Toast the bread.\nServe.");
        var trashed = await s.AddAsync("Old Pie", steps: "Crust\nRoll the dough.\nBake.");
        (await s.Recipes.DeleteAsync(trashed.Id, RecipeTestScope.UserId, Ct)).ShouldBeTrue();
        var before = (await s.Recipes.GetForEditAsync(steak.Id, Ct))!.Edit.StepsText;

        (await s.StepReview.RunOnceAsync(Ct)).ShouldBeTrue();

        var items = await s.StepReview.ListAsync(Ct);
        items.Select(i => (i.Title, i.InTrash, string.Join("|", i.Names))).ShouldBe(
        [
            ("Old Pie", true, "Crust"),
            ("Pepper Steak With Rice", false, "Pepper Steak|Rice"),
        ]);
        (await s.Recipes.GetForEditAsync(steak.Id, Ct))!.Edit.StepsText.ShouldBe(before);
    }

    [Fact]
    [Trait("Req", "AC-158")]
    public async Task It_runs_once_and_a_fresh_install_just_records_it()
    {
        await using var s = await RecipeTestScope.CreateAsync();

        (await s.StepReview.RunOnceAsync(Ct)).ShouldBeTrue();
        (await s.Settings.GetAsync(SettingKeys.StepReviewDone, Ct)).ShouldNotBeNull();
        (await s.StepReview.CountAsync(Ct)).ShouldBe(0);

        await s.AddAsync("Added Later", steps: PepperSteak);
        (await s.StepReview.RunOnceAsync(Ct)).ShouldBeFalse();
        (await s.StepReview.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact]
    [Trait("Req", "AC-159")]
    public async Task Done_takes_one_off_clear_empties_the_list_and_purged_recipes_drop_out()
    {
        await using var s = await RecipeTestScope.CreateAsync();
        var a = await s.AddAsync("Steak A", steps: PepperSteak);
        var b = await s.AddAsync("Steak B", steps: PepperSteak);
        var c = await s.AddAsync("Steak C", steps: PepperSteak);
        await s.StepReview.RunOnceAsync(Ct);

        await s.StepReview.DismissAsync(a.Id, Ct);
        await s.StepReview.DismissAsync(999_999, Ct);
        (await s.StepReview.ListAsync(Ct)).Select(i => i.RecipeId).ShouldBe([b.Id, c.Id]);

        await s.Db.Recipes.Where(r => r.Id == c.Id).ExecuteDeleteAsync(Ct);
        (await s.StepReview.ListAsync(Ct)).Select(i => i.RecipeId).ShouldBe([b.Id]);

        await s.StepReview.ClearAsync(Ct);
        (await s.StepReview.CountAsync(Ct)).ShouldBe(0);
        (await s.Settings.GetAsync(SettingKeys.StepReviewFlags, Ct)).ShouldBeNull();
        (await s.StepReview.RunOnceAsync(Ct)).ShouldBeFalse();
    }

    [Fact]
    public async Task A_damaged_list_reads_as_empty()
    {
        await using var s = await RecipeTestScope.CreateAsync();
        await s.Settings.SetAsync(SettingKeys.StepReviewFlags, "{not json", Ct);

        (await s.StepReview.ListAsync(Ct)).ShouldBeEmpty();
    }
}

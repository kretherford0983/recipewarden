using System.IO.Compression;
using Microsoft.EntityFrameworkCore;
using RecipeWarden.Core.Recipes;
using RecipeWarden.Infrastructure.Recipes;
using RecipeWarden.Tests.Shared;

namespace RecipeWarden.Infrastructure.Tests;

/// <summary>BR-145, AC-164, AC-165, ADR 0058 D7 (#79): card photos added, reordered and removed after saving.</summary>
[Trait("Req", "BR-145")]
[Trait("Req", "FR-IMP-13")]
public sealed class BR_145_CardPhotoEditTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>A saved picture; give each its own width so the files can be told apart in the export.</summary>
    private static async Task<string> ImageAsync(RecipeTestScope t, int width = 300) =>
        (await t.Images.SaveAsync(TestImages.Jpeg(width, 200), null, RecipeTestScope.UserId, Ct)).Id.ShouldNotBeNull();

    [Fact]
    [Trait("Req", "AC-164")]
    public async Task Any_recipe_takes_card_photos_in_the_order_added_up_to_four()
    {
        await using var t = await RecipeTestScope.CreateAsync();
        var saved = await t.AddAsync("Typed In Cake");
        var before = (await t.Recipes.GetForEditAsync(saved.Id, Ct))!;
        before.CardImageIds.ShouldBeEmpty();

        var ids = new List<string>();
        for (var i = 0; i < CardPhotoRules.MaxCardPhotos; i++)
        {
            var id = await ImageAsync(t);
            ids.Add(id);
            (await t.Recipes.AddCardImageAsync(saved.Id, id, RecipeTestScope.UserId, Ct)).ShouldBeNull();
        }

        (await t.Recipes.AddCardImageAsync(saved.Id, await ImageAsync(t), RecipeTestScope.UserId, Ct)).ShouldBe(CardPhotoRules.TooMany);
        (await t.Recipes.AddCardImageAsync(999_999, ids[0], RecipeTestScope.UserId, Ct)).ShouldBe(RecipeService.CardRecipeMissing);

        var after = (await t.Recipes.GetForEditAsync(saved.Id, Ct))!;
        after.CardImageIds.ShouldBe(ids);
        after.Version.ShouldBe(before.Version, "photos are their own uploads and never touch the form's version (BR-06)");
        (await t.Recipes.GetForReadingAsync(saved.Slug!, false, Ct)).Recipe!.CardImageIds.ShouldBe(ids);
    }

    [Fact]
    [Trait("Req", "AC-165")]
    public async Task Move_and_remove_change_the_order_shown_and_exported_and_a_removed_photo_is_cleaned_up()
    {
        var clock = new ManualClock();
        await using var t = await RecipeTestScope.CreateAsync(clock);
        var saved = await t.AddAsync("Family Card Cookies");
        string[] ids = [await ImageAsync(t, 310), await ImageAsync(t, 320), await ImageAsync(t, 330)];
        foreach (var id in ids)
        {
            (await t.Recipes.AddCardImageAsync(saved.Id, id, RecipeTestScope.UserId, Ct)).ShouldBeNull();
        }

        (await t.Recipes.MoveCardImageAsync(saved.Id, 2, -1, RecipeTestScope.UserId, Ct)).ShouldBeTrue();
        (await t.Recipes.GetForEditAsync(saved.Id, Ct))!.CardImageIds.ShouldBe([ids[0], ids[2], ids[1]]);
        (await t.Recipes.MoveCardImageAsync(saved.Id, 0, -1, RecipeTestScope.UserId, Ct)).ShouldBeFalse("already first");
        (await t.Recipes.MoveCardImageAsync(saved.Id, 0, 2, RecipeTestScope.UserId, Ct)).ShouldBeFalse("one place at a time");

        (await t.Recipes.RemoveCardImageAsync(saved.Id, 0, RecipeTestScope.UserId, Ct)).ShouldBeTrue();
        (await t.Recipes.RemoveCardImageAsync(saved.Id, 7, RecipeTestScope.UserId, Ct)).ShouldBeFalse();
        (await t.Recipes.GetForEditAsync(saved.Id, Ct))!.CardImageIds.ShouldBe([ids[2], ids[1]]);
        (await t.Db.RecipeCardImages.AsNoTracking().Where(c => c.RecipeId == saved.Id).OrderBy(c => c.Position).Select(c => c.Position)
            .ToListAsync(Ct)).ShouldBe([0, 1], "positions stay 0, 1, … after a removal");

        await using (var zip = new MemoryStream())
        {
            (await t.Exporter.WriteZipAsync(zip, saved.Id, null, Ct)).ShouldBeTrue();
            zip.Position = 0;
            using var archive = new ZipArchive(zip);
            var entries = archive.Entries.Select(e => e.FullName).ToList();
            entries.ShouldContain("card-1.webp");
            entries.ShouldContain("card-2.webp");
            entries.ShouldNotContain("card-3.webp");
            using var first = new MemoryStream();
            await using (var s = archive.GetEntry("card-1.webp")!.Open())
            {
                await s.CopyToAsync(first, Ct);
            }

            var expected = await File.ReadAllBytesAsync((await t.Images.FindAsync(ids[2], false, canSeeAll: true, Ct))!.Path, Ct);
            first.ToArray().ShouldBe(expected, "the export follows the new order");
        }

        clock.Advance(TimeSpan.FromHours(25));
        (await t.Images.PurgeOrphansAsync(Ct)).ShouldBe(1, "only the removed card photo is unreferenced");
        (await t.Images.FindAsync(ids[0], false, canSeeAll: true, Ct)).ShouldBeNull();
        (await t.Images.FindAsync(ids[1], false, canSeeAll: true, Ct)).ShouldNotBeNull();
    }
}

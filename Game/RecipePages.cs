using System;
using System.Linq;
using Alta.Crafting;
using Alta.Networking;
using Alta.Pages;
using UnityEngine;

namespace CheetosFarming
{
    // The watering can's recipe page. The crafting books already in a world keep the pages they were saved with, so
    // the can's page never shows up in them by itself: "farm bookpage" puts it in.
    public static class RecipePages
    {
        // farm bookpage: the world "finds" the can's page, so every crafting book that has the recipe (all of them,
        // see ToolRecipes) puts it in, the same as when a player drops a loose page into a book. Saved with the world.
        public static string IntoBooks()
        {
            GenericCraftingRecipe recipe = ToolRecipes.CanRecipe;
            if (recipe == null) return "the watering can has no recipe (see the log)";
            GlobalPagesManager g = GlobalPagesManager.Instance;
            var basis = recipe as IPageBasis;
            if (g == null || basis == null) return "no page manager in this game version";
            // Its list of found pages loads with the world (once a player is on).
            if (HarmonyLib.Traverse.Create(g).Field("addedPages").GetValue() == null) return "the world isn't loaded yet: try again once a player is on";
            int provider = basis.GetProviderID(PreferredProvider(recipe));
            uint hash = basis.GetHash();
            if (!GlobalPagesManager.IsNew(provider, hash)) return "the crafting books already have the watering can page";
            g.AddPage(provider, hash);
            Main.Log.Msg("watering can page added to the crafting books");
            return "the watering can page is now in every crafting book";
        }

        // The page style of the books the recipe is in (the crafting books'), so it reads like their pages.
        static int PreferredProvider(UnityEngine.Object recipe)
        {
            PageCollection c = Alta.HashedGeneralValue<PageCollection>.All.FirstOrDefault(x => x != null && x.PageBases != null && x.PageBases.Contains(recipe));
            return c != null ? c.PreferredProvider : 0;
        }
    }
}

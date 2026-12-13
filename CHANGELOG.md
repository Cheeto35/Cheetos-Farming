# Changelog

## 1.2.0

- Works with [Town Fishing](https://github.com/calebv2/TownFishing), Vman's fishing mod. Its fish slices make a sandwich and a pie for
  each of its five fish. A fish dish gives the whole cooked fish's own effects, made stronger: 1.25 times in a
  sandwich and 1.5 times in a pie, for both strength and length. Town Fishing isn't needed: without it there are no
  fish slices to make them from.
- A server's own `kitchen.txt` that has no fish dishes gets the built-in ones added.
- The kitchen's slots also take items another mod adds after this one loads (Town Fishing's fish slices arrive
  that way).

## 1.1.0

- The grinding wheel turns the smallest whole form of a plant (a half, a pumpkin piece, a berry, a cabbage, an apple
  core) into seeds, one each.
- The grinding wheel's and the mixing bowl's slots hold up to 3 hand stacks, like the oven's. They still make one
  recipe each time the crank goes round.
- Cooked halves and pumpkin pieces cut into slices, the same as raw ones.
- Sandwich fillings go on in any order, and two open halves join into one sandwich.
- Digging into an existing plot three times with a shovel gets rid of it.
- Fixed: the Hoe Head could only be forged by hammering where a spade's blade would be; its forging spots are on
  its blade now.
- Fixed: water couldn't be poured into the kitchen's mixing bowl on a server that had no farm plots yet.
- Fixed: there was no way to get Big Cave Mushroom seeds. Cutting down one of the big mushrooms in the mines now
  drops 2 seeds, however long it's been there.
- Fixed: moving the kitchen while nobody was near it left the old building standing; it's now removed as soon as
  it loads.
- The kitchen's guide book is drawn from the mod's built-in recipes, the same on the server and in players' games, and
  a page that can't be drawn is left blank instead of losing the whole book (and with it the lectern). If the lectern
  is still missing, the server log says why.

## 1.0.0

First release.

### Farming

- Hoe and Pitchfork, smithed like the game's tools: their heads pour from moulds in the smelter (5 ingots of any
  metal), and the heads and moulds turn up as loot.
- Dig square farm plots into flat ground with the Hoe. They line up on a grid.
- Seeds for 18 crops, from cutting up whole produce or from harvests. A blueberry cuts into a single seed.
- Water plots with anything that pours. One watering lasts 12 hours, and crops only grow while the soil is wet.
  Crops never die.
- Farmed crops grow twice as fast and give 2.5 times as much as wild ones (both can be changed).
- Farms catch up on growth when players come back, counting only the time the server was running.
- Pulled-up crops come out of the ground as a whole plant with the produce on it. Fruit grows on small copies of the
  game's trees and bushes, and pumpkins and mushrooms on a vine or clump that stays and regrows.
- Pitchfork: turn the soil for faster growth, or clear a plot. Axe: chop down a plant you don't want.
- Empty plots nobody touches for 3 days turn back into ground.

### New crops

- Wheat, corn, strawberries and cabbage, plus both cave mushrooms as farmable crops.
- The new crops, along with potatoes, carrots, onions and garlic, grow wild beside the kitchen, in the Upper Town
  Farmlands and in the Hebios bandit camps while players are nearby.
- Corn, cabbage and strawberries work in the game's stews in place of potato, eggplant and berries.

### Watering can

- Built at the crafting table piece by piece: plates, buckles and leather straps, nailed together. Each part of the
  finished can shows the metal or leather it was made from.
- Held by its carrying handle or back grip in one hand. Holds 3 levels of water and waters 10 plots per fill.

### Kitchen

- A kitchen hall in town, built to match the town's buildings, with a grinding wheel, a mixing bowl and an oven, a guide book with every recipe, and a water crate that never runs dry.
- Grind wheat and corn into flour and cornmeal, mix doughs and raw pies, and bake them 5 at a time.
- Bread, cornbread, glow buns and nine kinds of pie, each with its own effect.
- Cut food into slices with any blade and stack them into ten kinds of sandwich by hand.
- Every dish keeps you fed for longer.

### Looks

- Hand-painted models in the game's style for every new crop, plant, tool head, food and the kitchen.
- Seed pouches, flour and cornmeal look like the game's pouch, recoloured with a picture on the front.
- Food is held the way you'd hold it: flat foods by the rim, loaves along their length.

using System;
using System.Linq;
using System.Text.Json;

static class Program
{
    static int count;

    static void Check(bool result, string description)
    {
        if (!result) throw new Exception(description);
        count++;
    }

    static void Main()
    {
        var game = DealerEconomy.NewGame();
        var second = DealerEconomy.NewGame();
        Check(game.market.Count == 4 && game.cash == 28000 && game.day == 1, "initial state");
        Check(second.market.Select(c => c.id).SequenceEqual(game.market.Select(c => c.id)), "deterministic listings");
        string id = game.market[0].id;
        var car = game.Find(id);
        Check(!game.DealerHaggle(id, 7300).ok, "inspection first");
        Check(game.DealerInspect(id).ok && car.inspected, "inspection reveals car");
        Check(!game.DealerHaggle(id, -1).ok && car.negotiationAttempts == 0, "invalid offer preserves attempts");
        Check(!game.DealerHaggle(id, 1).ok && car.negotiationAttempts == 1, "lowball rejected");
        Check(game.DealerHaggle(id, 7300).ok && car.CurrentPrice == 7300, "fair counteroffer accepted");
        Check(!game.DealerHaggle(id, 7400).ok && car.CurrentPrice == 7300, "no replacing accepted deal");
        Check(game.DealerBuy(id).ok && game.cash == 20700 && game.inventory.Count == 1, "accepted price transfers ownership");
        Check(!game.DealerBuy(id).ok && game.cash == 20700, "no duplicate purchase");
        Check(!game.DealerSell(id).ok, "sale requires offer");
        var initialOffer = game.DealerRequestOffer(id);
        Check(initialOffer.ok && game.DealerRequestOffer(id).amount == initialOffer.amount, "no buyer reroll per day");
        int repairCost = game.RepairCost(car);
        Check(game.DealerRepair(id).amount == repairCost && car.condition == 100 && car.offerPrice == 0, "repair charges and invalidates old offer");
        Check(!game.DealerRepair(id).ok, "repair not charged twice");
        Check(game.DealerClean(id).ok && car.cleanliness == 100 && game.CleanCost(car) == 0, "clean restores condition");
        int saleAmount = game.DealerRequestOffer(id).amount, beforeSale = game.cash;
        Check(saleAmount > initialOffer.amount && game.DealerSell(id).ok, "clean and repaired car attracts better offer");
        Check(game.cash == beforeSale + saleAmount && game.sold == 1 && game.reputation == 2, "sale credits and upgrades reputation");
        Check(game.Find(id) == null && !game.DealerSell(id).ok, "no double sale");
        Check(game.DealerUpgrade().ok && game.Capacity == 3 && !game.DealerUpgrade().ok, "garage unlocks after sales");
        Check(!game.DealerBuy(game.market.Last().id).ok, "unaffordable luxury vehicle cannot be purchased");

        game = DealerEconomy.NewGame();
        string toros = game.market[2].id, atlas = game.market[3].id;
        game.cash = 100000;
        Check(game.DealerBuy(id).ok && game.DealerBuy(toros).ok, "use both starter spaces");
        Check(!game.DealerBuy(atlas).ok && game.inventory.Count == 2, "capacity enforced independently of wallet");
        Check(!game.DealerRepair(atlas).ok && !game.DealerClean(atlas).ok, "cannot modify dealer vehicles");
        game.DealerInspect(atlas);
        for (int i = 0; i < 3; i++) game.DealerHaggle(atlas, 10);
        Check(!game.DealerHaggle(atlas, 25000).ok, "negotiation attempts bounded");
        game.DealerRequestOffer(id);
        Check(game.DealerNextDay().ok && game.market.Count == 4 && game.day == 2, "day replenishes market");
        Check(game.Find(id) != null && game.Find(id).offerPrice == 0 && game.Find(atlas) == null, "owned cars persist, stale offer and listings expire");

        var options = new JsonSerializerOptions { IncludeFields = true };
        var restored = JsonSerializer.Deserialize<DealerEconomy>(JsonSerializer.Serialize(game, options), options);
        Check(restored.cash == game.cash && restored.inventory[0].id == id && restored.marketSerial == game.marketSerial, "public fields serialize and restore");
        game.DealerNextDay(); restored.DealerNextDay();
        Check(restored.market.Select(c => c.askingPrice).SequenceEqual(game.market.Select(c => c.askingPrice)), "saved continuation is deterministic");
        Check(restored.market.Select(c => c.id).SequenceEqual(game.market.Select(c => c.id)), "saved continuation preserves IDs");

        var marathon = DealerEconomy.NewGame();
        for (int d = 0; d < 400; d++)
        {
            int oldCash = marathon.cash;
            var least = marathon.market.OrderBy(c => c.CurrentPrice).First();
            Check(marathon.DealerBuy(least.id).ok && marathon.DealerRequestOffer(least.id).ok && marathon.DealerSell(least.id).ok, "daily market remains viable");
            Check(marathon.cash >= oldCash && marathon.cash >= 0, "viable margin");
            marathon.DealerNextDay();
        }
        Console.WriteLine("Dealer economy: " + count + " checks passed");
    }
}

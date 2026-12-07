using System;
using System.Collections.Generic;

[Serializable]
public sealed class DealerCar
{
    public string id, model, body, seller;
    public int assetIndex, condition, cleanliness, mileage;
    public int askingPrice, negotiatedPrice, acquiredPrice, offerPrice;
    public bool inspected;
    public int negotiationAttempts;

    public int CurrentPrice { get { return negotiatedPrice > 0 ? negotiatedPrice : askingPrice; } }
}

public sealed class DealerResult
{
    public readonly bool ok;
    public readonly string message;
    public readonly int amount;

    public DealerResult(bool ok, string message, int amount = 0)
    {
        this.ok = ok;
        this.message = message;
        this.amount = amount;
    }
}

/// <summary>Game rules only. Public fields allow Unity JsonUtility to preserve a session.</summary>
[Serializable]
public sealed class DealerEconomy
{
    public const int StartingCash = 28000;
    public const int LastGarageLevel = 3;
    public const int MaxNegotiationAttempts = 3;

    public int cash = StartingCash, day = 1, reputation, sold, garageLevel = 1;
    public int marketSerial;
    public List<DealerCar> market = new List<DealerCar>();
    public List<DealerCar> inventory = new List<DealerCar>();

    static readonly string[] Models = { "Ardıç C1", "Poyraz S2", "Toros R4", "Atlas GT" };
    static readonly string[] Bodies = { "Hatchback", "Sedan", "SUV", "Spor" };
    static readonly string[] Sellers = { "Deniz", "Mert", "Derya", "Selin", "Arda", "Ece" };
    static readonly int[] BaseValues = { 14500, 18200, 24400, 31800 };

    public int Capacity { get { return 1 + Math.Max(1, Math.Min(LastGarageLevel, garageLevel)); } }
    public int UpgradeCost { get { return garageLevel == 1 ? 6500 : garageLevel == 2 ? 14000 : 0; } }

    public static DealerEconomy NewGame()
    {
        var game = new DealerEconomy();
        game.AddListing(0, 65, 44, 142000, 7900, Sellers[0]);
        game.AddListing(1, 79, 72, 102000, 13100, Sellers[1]);
        game.AddListing(2, 57, 60, 162000, 12150, Sellers[2]);
        game.AddListing(3, 87, 82, 48000, 25400, Sellers[3]);
        return game;
    }

    void AddListing(int type, int condition, int cleanliness, int mileage, int askingPrice, string seller)
    {
        market.Add(new DealerCar {
            id = "car-" + (++marketSerial),
            model = Models[type], body = Bodies[type], seller = seller, assetIndex = type,
            condition = condition, cleanliness = cleanliness, mileage = mileage, askingPrice = askingPrice
        });
    }

    static DealerCar Lookup(List<DealerCar> garage, string id)
    {
        if (string.IsNullOrEmpty(id) || garage == null) return null;
        return garage.Find(car => car != null && car.id == id);
    }

    public DealerCar Find(string id) { return Lookup(inventory, id) ?? Lookup(market, id); }

    static DealerResult Yes(string message, int amount = 0) { return new DealerResult(true, message, amount); }
    static DealerResult No(string message, int amount = 0) { return new DealerResult(false, message, amount); }
    static int Clamp(int value, int lo, int hi) { return Math.Max(lo, Math.Min(hi, value)); }
    static int RoundToTen(int value) { return ((value + 5) / 10) * 10; }

    public int Estimate(DealerCar car)
    {
        if (car == null) return 0;
        int baseValue = BaseValues[Clamp(car.assetIndex, 0, BaseValues.Length - 1)];
        // Keep cosmetic, mechanical and mileage deductions independent.
        int mileageDeduction = Clamp(car.mileage / 10000, 0, 20);
        int valuePercent = 44 + Clamp(car.condition, 0, 100) * 42 / 100
            + Clamp(car.cleanliness, 0, 100) * 14 / 100 - mileageDeduction;
        return RoundToTen(baseValue * valuePercent / 100);
    }

    public int RepairCost(DealerCar car)
    {
        return car == null ? 0 : (100 - Clamp(car.condition, 0, 100)) * (45 + 10 * Clamp(car.assetIndex, 0, 3));
    }

    public int CleanCost(DealerCar car)
    {
        return car == null ? 0 : (100 - Clamp(car.cleanliness, 0, 100)) * 5;
    }

    public DealerResult DealerInspect(string id)
    {
        var car = Find(id);
        if (car == null) return No("Bu araç artık burada değil.");
        car.inspected = true;
        return Yes("İnceleme tamamlandı.", Estimate(car));
    }

    public DealerResult DealerHaggle(string id, int price)
    {
        var car = Lookup(market, id);
        if (car == null) return No("Bu ilan artık açık değil.");
        if (!car.inspected) return No("Pazarlık etmeden önce aracı incele.");
        if (car.negotiatedPrice > 0) return No("Bu araç için fiyat zaten kesinleşti.", car.negotiatedPrice);
        if (price <= 0 || price >= car.askingPrice) return No("İlan fiyatının altında, sıfırdan büyük bir teklif gir.");
        if (car.negotiationAttempts >= MaxNegotiationAttempts) return No("Satıcı artık pazarlık yapmıyor.");
        car.negotiationAttempts++;
        int flex = 7 + Clamp((100 - car.condition) / 7, 0, 8) + Clamp(reputation / 4, 0, 3);
        int minimum = ((car.askingPrice * (100 - flex) + 999) / 1000) * 10;
        if (price < minimum) return No("Satıcı bu teklifi düşük buldu.");
        car.negotiatedPrice = price;
        return Yes("Satıcı teklifini kabul etti.", price);
    }

    public DealerResult DealerBuy(string id)
    {
        var car = Lookup(market, id);
        if (car == null) return No("Bu ilan artık açık değil.");
        if (inventory.Count >= Capacity) return No("Galeride boş park yeri yok.");
        int price = car.CurrentPrice;
        if (cash < price) return No("Bu araç için yeterli paran yok.", price);
        cash -= price;
        market.Remove(car);
        car.acquiredPrice = price;
        car.inspected = true;
        inventory.Add(car);
        return Yes("Araç galeriye eklendi.", price);
    }

    public DealerResult DealerRepair(string id)
    {
        var car = Lookup(inventory, id);
        if (car == null) return No("Yalnızca galerindeki araçları onarabilirsin.");
        int cost = RepairCost(car);
        if (cost == 0) return No("Bu aracın onarıma ihtiyacı yok.");
        if (cash < cost) return No("Onarım için yeterli paran yok.", cost);
        cash -= cost;
        car.condition = 100;
        car.offerPrice = 0;
        return Yes("Mekanik onarım bitti.", cost);
    }

    public DealerResult DealerClean(string id)
    {
        var car = Lookup(inventory, id);
        if (car == null) return No("Yalnızca galerindeki araçları temizleyebilirsin.");
        int cost = CleanCost(car);
        if (cost == 0) return No("Bu araç zaten temiz.");
        if (cash < cost) return No("Temizlik için yeterli paran yok.", cost);
        cash -= cost;
        car.cleanliness = 100;
        car.offerPrice = 0;
        return Yes("Araç temizlendi.", cost);
    }

    public DealerResult DealerRequestOffer(string id)
    {
        var car = Lookup(inventory, id);
        if (car == null) return No("Bu araç galerinde yok.");
        if (car.offerPrice > 0) return Yes("Alıcının bugünkü teklifi.", car.offerPrice);
        int appraisal = Estimate(car);
        // Positive variation rewards reputation without making repeated clicks reroll the buyer.
        int factor = 96 + Math.Min(reputation / 2, 10) + Math.Abs((day + car.assetIndex * 3) % 7);
        car.offerPrice = RoundToTen(appraisal * factor / 100);
        return Yes("Bir alıcı teklif verdi.", car.offerPrice);
    }

    public DealerResult DealerSell(string id)
    {
        var car = Lookup(inventory, id);
        if (car == null) return No("Bu araç galerinde yok.");
        if (car.offerPrice <= 0) return No("Önce alıcıdan teklif iste.");
        int price = car.offerPrice;
        cash += price;
        inventory.Remove(car);
        sold++;
        reputation += car.condition >= 85 ? 2 : 1;
        return Yes("Satış tamamlandı.", price);
    }

    public DealerResult DealerUpgrade()
    {
        int cost = UpgradeCost;
        if (cost <= 0) return No("Galeri en yüksek seviyede.");
        if (sold < (garageLevel == 1 ? 1 : 4)) return No("Bu geliştirme için daha fazla araç sat.");
        if (cash < cost) return No("Geliştirme için yeterli paran yok.", cost);
        cash -= cost;
        garageLevel++;
        return Yes("Galerine bir park yeri eklendi.", cost);
    }

    public DealerResult DealerNextDay()
    {
        day++;
        market.Clear();
        foreach (var car in inventory) car.offerPrice = 0;
        // The same day and saved history always reconstruct the same market.
        for (int i = 0; i < 4; i++)
        {
            int seed = (int)(((long)day * 997 + 79 * i) % 1000000);
            int type = (i + day - 1) % 4;
            int condition = 52 + (seed * 31 % 41);
            int cleanliness = 36 + (seed * 17 % 58);
            int mileage = 37000 + (seed * 211 % 158000);
            var draft = new DealerCar { assetIndex = type, condition = condition, cleanliness = cleanliness, mileage = mileage };
            int margin = 83 + seed % 12;
            int price = RoundToTen(Estimate(draft) * margin / 100);
            AddListing(type, condition, cleanliness, mileage, price, Sellers[(day + i * 3) % Sellers.Length]);
        }
        return Yes("Yeni gün başladı. Pazarda dört yeni ilan var.", day);
    }
}

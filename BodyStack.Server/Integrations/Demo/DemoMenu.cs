namespace BodyStack.Server.Integrations.Demo;

/// <summary>The dishes of the demo, in rotation, so the same one never comes two days in a row.</summary>
internal static class DemoMenu
{
    //                                       Polish                       English                      protein fat carbs fiber sugars salt
    private static readonly DemoFood Oats = new("Płatki owsiane", "Rolled oats", 13, 7, 59, 10, 1, 0.02);
    private static readonly DemoFood Milk = new("Mleko 2%", "Milk 2%", 3.4, 2, 4.9, 0, 4.9, 0.1);
    private static readonly DemoFood Coffee = new("Kawa z mlekiem", "Coffee with milk", 1.2, 0.8, 1.8, 0, 1.8, 0.04);
    private static readonly DemoFood Banana = new("Banan", "Banana", 1.1, 0.3, 20.5, 2.6, 14, 0);
    private static readonly DemoFood Apple = new("Jabłko", "Apple", 0.3, 0.2, 12, 2.4, 10.4, 0);
    private static readonly DemoFood Blueberries = new("Borówki", "Blueberries", 0.7, 0.3, 12.1, 2.4, 10, 0);
    private static readonly DemoFood Walnuts = new("Orzechy włoskie", "Walnuts", 15, 65, 7, 6.7, 2.6, 0);
    private static readonly DemoFood Almonds = new("Migdały", "Almonds", 21, 50, 9, 12.5, 4.4, 0);
    private static readonly DemoFood Honey = new("Miód", "Honey", 0.3, 0, 80, 0.2, 79, 0);
    private static readonly DemoFood RyeBread = new("Chleb żytni", "Rye bread", 6.5, 1.5, 45, 7, 3, 1.1);
    private static readonly DemoFood Roll = new("Bułka grahamka", "Graham roll", 9, 2, 51, 5, 3, 1.2);
    private static readonly DemoFood Butter = new("Masło", "Butter", 0.7, 82, 0.7, 0, 0.7, 0.02);
    private static readonly DemoFood Egg = new("Jajko", "Egg", 12.5, 9.7, 0.6, 0, 0.6, 0.35);
    private static readonly DemoFood Ham = new("Szynka z indyka", "Turkey ham", 19, 2.5, 1.5, 0, 1, 2);
    private static readonly DemoFood Gouda = new("Ser gouda", "Gouda cheese", 25, 27, 0.1, 0, 0.1, 2);
    private static readonly DemoFood Twarog = new("Twaróg półtłusty", "Curd cheese", 18, 4.7, 3.7, 0, 3.7, 0.1);
    private static readonly DemoFood Skyr = new("Skyr naturalny", "Plain skyr", 12, 0, 4.1, 0, 4.1, 0.1);
    private static readonly DemoFood Yoghurt = new("Jogurt naturalny", "Plain yoghurt", 4.5, 3, 5.5, 0, 5.5, 0.13);
    private static readonly DemoFood Granola = new("Granola", "Granola", 9.5, 15, 61, 7.5, 20, 0.2);
    private static readonly DemoFood Jam = new("Dżem truskawkowy", "Strawberry jam", 0.4, 0.1, 40, 1, 38, 0.02);
    private static readonly DemoFood Hummus = new("Hummus", "Hummus", 7, 18, 11, 5.5, 1, 1.1);
    private static readonly DemoFood Tomato = new("Pomidor", "Tomato", 0.9, 0.2, 2.9, 1.2, 2.6, 0.01);
    private static readonly DemoFood Cucumber = new("Ogórek", "Cucumber", 0.7, 0.1, 2.4, 0.5, 2, 0);
    private static readonly DemoFood Salad = new("Sałatka z warzyw", "Mixed salad", 1.2, 0.3, 3.5, 1.8, 2.6, 0.03);
    private static readonly DemoFood OliveOil = new("Oliwa z oliwek", "Olive oil", 0, 100, 0, 0, 0, 0);
    private static readonly DemoFood Chicken = new("Pierś z kurczaka z patelni", "Pan-fried chicken breast", 30, 4.5, 0, 0, 0, 0.6);
    private static readonly DemoFood Salmon = new("Łosoś pieczony", "Baked salmon", 23, 14, 0, 0, 0, 0.5);
    private static readonly DemoFood Beef = new("Gulasz wołowy", "Beef stew", 15, 7, 4, 0.8, 1.5, 0.8);
    private static readonly DemoFood Bolognese = new("Sos boloński", "Bolognese sauce", 8.5, 6, 5.5, 1.2, 3.5, 0.8);
    private static readonly DemoFood LentilCurry = new("Curry z soczewicy", "Lentil curry", 6, 4.5, 13, 4, 2.5, 0.7);
    private static readonly DemoFood Meatballs = new("Klopsiki w sosie pomidorowym", "Meatballs in tomato sauce", 12, 9, 6, 1, 3, 0.9);
    private static readonly DemoFood Rice = new("Ryż gotowany", "Boiled rice", 2.7, 0.3, 28, 0.4, 0.1, 0);
    private static readonly DemoFood Pasta = new("Makaron gotowany", "Boiled pasta", 5.5, 0.9, 30, 1.8, 0.6, 0);
    private static readonly DemoFood Potatoes = new("Ziemniaki gotowane", "Boiled potatoes", 1.9, 0.1, 17, 1.8, 0.9, 0.3);
    private static readonly DemoFood Buckwheat = new("Kasza gryczana gotowana", "Boiled buckwheat", 4, 1.1, 20, 2.7, 0.4, 0);
    private static readonly DemoFood Coleslaw = new("Surówka z marchewki i jabłka", "Carrot and apple slaw", 0.8, 2.5, 9, 2.4, 7.5, 0.1);
    private static readonly DemoFood Broccoli = new("Brokuły na parze", "Steamed broccoli", 2.8, 0.4, 4, 3.3, 1.4, 0.03);
    private static readonly DemoFood Pierogi = new("Pierogi ruskie", "Potato and cheese pierogi", 6.5, 5, 29, 2, 1.8, 0.9);
    private static readonly DemoFood SourCream = new("Śmietana 18%", "Sour cream 18%", 2.5, 18, 3.6, 0, 3.6, 0.1);
    private static readonly DemoFood TomatoSoup = new("Zupa pomidorowa z makaronem", "Tomato soup with noodles", 1.8, 1.8, 7.5, 0.7, 2.6, 0.7);
    private static readonly DemoFood Pizza = new("Pizza margherita", "Pizza margherita", 11, 9, 32, 2.2, 3.5, 1.3);
    private static readonly DemoFood Tortilla = new("Tortilla pszenna", "Wheat tortilla", 8, 6.5, 50, 3, 2.5, 1.2);
    private static readonly DemoFood Mozzarella = new("Mozzarella", "Mozzarella", 18, 18, 1.5, 0, 1, 0.5);
    private static readonly DemoFood Tuna = new("Tuńczyk w sosie własnym", "Tuna in water", 25, 0.8, 0, 0, 0, 0.9);
    private static readonly DemoFood Chocolate = new("Gorzka czekolada 70%", "Dark chocolate 70%", 8, 42, 36, 11, 29, 0.02);
    private static readonly DemoFood Cheesecake = new("Sernik", "Cheesecake", 8, 16, 30, 0.6, 22, 0.4);
    private static readonly DemoFood PeanutButter = new("Masło orzechowe", "Peanut butter", 25, 50, 13, 7, 6, 0.5);
    private static readonly DemoFood ProteinBar = new("Baton proteinowy", "Protein bar", 33, 14, 33, 9, 4, 0.5);
    private static readonly DemoFood Gel = new("Żel energetyczny", "Energy gel", 0, 0, 62, 0, 28, 0.3);
    private static readonly DemoFood SportsDrink = new("Napój izotoniczny", "Isotonic drink", 0, 0, 6, 0, 5, 0.1);

    public static readonly DemoPortion[][] Breakfasts =
    [
        [new(Oats, 70, true), new(Milk, 250), new(Banana, 120), new(Walnuts, 15), new(Coffee, 200)],
        [new(RyeBread, 110, true), new(Egg, 112), new(Butter, 10), new(Tomato, 120), new(Coffee, 200)],
        [new(Skyr, 200), new(Granola, 65, true), new(Blueberries, 100), new(Honey, 15), new(Coffee, 200)],
        [new(Roll, 120, true), new(Ham, 50), new(Gouda, 25), new(Cucumber, 80), new(Coffee, 200)],
        [new(Oats, 65, true), new(Yoghurt, 200), new(Apple, 160), new(PeanutButter, 20), new(Coffee, 200)],
    ];

    public static readonly DemoPortion[][] SecondBreakfasts =
    [
        [new(Banana, 120), new(Almonds, 25, true)],
        [new(Roll, 70, true), new(Twarog, 60), new(Jam, 25)],
        [new(RyeBread, 70, true), new(Hummus, 40), new(Cucumber, 60)],
        [new(Yoghurt, 180), new(Granola, 40, true)],
        [new(Apple, 170), new(ProteinBar, 50)],
    ];

    /// <summary>What a long run needs: some of it on the way, the rest right after.</summary>
    public static readonly DemoPortion[] LongRunFuel =
        [new(Gel, 80), new(SportsDrink, 500), new(Banana, 120), new(Roll, 80, true), new(Ham, 40)];

    public static readonly DemoPortion[][] Dinners =
    [
        [new(Chicken, 160), new(Rice, 230, true), new(Broccoli, 150), new(OliveOil, 10)],
        [new(TomatoSoup, 300), new(Pierogi, 260, true), new(SourCream, 30)],
        [new(Bolognese, 220), new(Pasta, 240, true), new(Gouda, 15)],
        [new(Beef, 260), new(Buckwheat, 220, true), new(Coleslaw, 150)],
        [new(Salmon, 140), new(Potatoes, 300, true), new(Salad, 150), new(OliveOil, 8)],
        [new(LentilCurry, 320), new(Rice, 200, true), new(Yoghurt, 60)],
        [new(Meatballs, 230), new(Potatoes, 280, true), new(Coleslaw, 150)],
        [new(Pizza, 330, true), new(Salad, 120)],
    ];

    public static readonly DemoPortion[][] Snacks =
    [
        [new(Banana, 120), new(PeanutButter, 20, true)],
        [new(Skyr, 150), new(Blueberries, 80), new(Honey, 10, true)],
        [new(Chocolate, 30, true), new(Apple, 160)],
        [new(Cheesecake, 100, true), new(Coffee, 200)],
        [new(Yoghurt, 180), new(Walnuts, 15, true)],
    ];

    public static readonly DemoPortion[][] Suppers =
    [
        [new(RyeBread, 110, true), new(Ham, 60), new(Gouda, 25), new(Tomato, 120)],
        [new(Tortilla, 120, true), new(Chicken, 100), new(Salad, 120), new(Yoghurt, 50)],
        [new(Egg, 168), new(RyeBread, 90, true), new(Butter, 8), new(Cucumber, 80)],
        [new(Pasta, 230, true), new(Tuna, 100), new(Tomato, 100), new(OliveOil, 10)],
        [new(Twarog, 180), new(RyeBread, 100, true), new(Tomato, 100), new(OliveOil, 5)],
        [new(Mozzarella, 90), new(Tomato, 150), new(Roll, 100, true), new(OliveOil, 8)],
        [new(Rice, 230, true), new(Chicken, 120), new(Salad, 150), new(OliveOil, 10)],
    ];

    public static DemoPortion[] On(DateOnly date, DemoPortion[][] dishes)
        => dishes[((date.DayNumber * 3) + (date.DayNumber / 7)) % dishes.Length];
}

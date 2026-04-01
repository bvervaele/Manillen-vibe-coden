using System.Text.Json;

namespace CardGame.API.Services;

public record Card(string Suit, string Rank, int Value);

public class GameService
{
    private static readonly string[] Suits = { "Hearts", "Diamonds", "Clubs", "Spades" };
    private static readonly (string Rank, int Value)[] Ranks =
    {
        ("7", 0), ("8", 0), ("9", 0), ("10", 10),
        ("Jack", 2), ("Queen", 3), ("King", 4), ("Ace", 11)
    };

    public static List<Card> CreateDeck()
    {
        var deck = new List<Card>();
        foreach (var suit in Suits)
            foreach (var (rank, value) in Ranks)
                deck.Add(new Card(suit, rank, value));
        return deck;
    }

    public static List<Card> Shuffle(List<Card> deck)
    {
        var rng = new Random();
        var shuffled = deck.ToList();
        for (int i = shuffled.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]);
        }
        return shuffled;
    }

    public static Dictionary<int, List<Card>> Deal(List<Card> deck)
    {
        var hands = new Dictionary<int, List<Card>>();
        for (int i = 0; i < 4; i++)
            hands[i] = deck.Skip(i * 8).Take(8).ToList();
        return hands;
    }

    public static int GetSuitIndex(string suit) => suit switch
    {
        "Hearts" => 0, "Diamonds" => 1, "Clubs" => 2, "Spades" => 3, _ => -1
    };

    public static int DetermineTrickWinner(List<(int Seat, Card Card)> trick, int trumpSuit)
    {
        var leadSuit = trick[0].Card.Suit;
        var trumpSuitName = Suits[trumpSuit];

        (int Seat, Card Card) winner = trick[0];

        foreach (var play in trick.Skip(1))
        {
            bool currentIsTrump = winner.Card.Suit == trumpSuitName;
            bool candidateIsTrump = play.Card.Suit == trumpSuitName;

            if (candidateIsTrump && !currentIsTrump)
            {
                winner = play;
            }
            else if (candidateIsTrump && currentIsTrump)
            {
                if (CardStrength(play.Card) > CardStrength(winner.Card))
                    winner = play;
            }
            else if (!candidateIsTrump && !currentIsTrump && play.Card.Suit == leadSuit)
            {
                if (winner.Card.Suit != leadSuit || CardStrength(play.Card) > CardStrength(winner.Card))
                    winner = play;
            }
        }

        return winner.Seat;
    }

    private static int CardStrength(Card card) => card.Rank switch
    {
        "7" => 1, "8" => 2, "9" => 3, "Jack" => 4,
        "Queen" => 5, "King" => 6, "10" => 7, "Ace" => 8,
        _ => 0
    };

    public static string Serialize<T>(T obj) => JsonSerializer.Serialize(obj);
    public static T Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json)!;
}

using System.Text.Json;

namespace CardGame.API.Services;

public static class Json
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true
    };
}

public record Card(string Suit, string Rank, int Value);

public class GameService
{
    private static readonly string[] Suits = { "Hearts", "Diamonds", "Clubs", "Spades" };

    // Manillen point values: 10=5, Ace=4, King=3, Queen=2, Jack=1, rest=0
    private static readonly (string Rank, int Value)[] Ranks =
    {
        ("7", 0), ("8", 0), ("9", 0), ("Jack", 1),
        ("Queen", 2), ("King", 3), ("Ace", 4), ("10", 5)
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

    public static string GetSuitName(int index) => Suits[index];

    public static int GetSuitIndex(string suit) => suit switch
    {
        "Hearts" => 0, "Diamonds" => 1, "Clubs" => 2, "Spades" => 3, _ => -1
    };

    public const int NoTrump = 4;

    public static int DetermineTrickWinner(List<(int Seat, Card Card)> trick, int trumpSuit)
    {
        var leadSuit = trick[0].Card.Suit;
        bool isNoTrump = trumpSuit == NoTrump;

        (int Seat, Card Card) winner = trick[0];

        if (isNoTrump)
        {
            foreach (var play in trick.Skip(1))
            {
                if (play.Card.Suit == leadSuit && (winner.Card.Suit != leadSuit || CardStrength(play.Card) > CardStrength(winner.Card)))
                    winner = play;
            }
        }
        else
        {
            var trumpSuitName = Suits[trumpSuit];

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
        }

        return winner.Seat;
    }

    // Manillen card strength: 10 (Manille) > Ace > King > Queen > Jack > 9 > 8 > 7
    private static int CardStrength(Card card) => card.Rank switch
    {
        "7" => 1, "8" => 2, "9" => 3, "Jack" => 4,
        "Queen" => 5, "King" => 6, "Ace" => 7, "10" => 8,
        _ => 0
    };

    /// <summary>
    /// Validates whether a card play is legal under Manillen rules:
    /// 1. Must follow lead suit if possible
    /// 2. If can't follow suit, must play trump if possible — UNLESS partner is winning the trick
    /// </summary>
    public static (bool IsValid, string? Error) ValidatePlay(Card card, List<Card> hand, List<TrickPlay> trick, int trumpSuit, int playerSeat)
    {
        if (trick.Count == 0)
            return (true, null);

        var leadSuit = trick[0].Card.Suit;

        // Must follow lead suit if possible
        if (card.Suit != leadSuit && hand.Any(c => c.Suit == leadSuit))
            return (false, "Must follow lead suit");

        // No trump rules: only follow-suit applies, no must-trump or overtrump
        if (trumpSuit == NoTrump)
            return (true, null);

        var trumpSuitName = Suits[trumpSuit];

        // If can't follow suit, must play trump if possible — unless partner is winning
        if (!hand.Any(c => c.Suit == leadSuit) && card.Suit != trumpSuitName && hand.Any(c => c.Suit == trumpSuitName))
        {
            var trickCards = trick.Select(t => (t.Seat, t.Card)).ToList();
            var currentWinner = DetermineTrickWinner(trickCards, trumpSuit);
            bool partnerIsWinning = GetTeam(currentWinner) == GetTeam(playerSeat);

            if (!partnerIsWinning)
                return (false, "Must play trump when you can't follow suit");
        }

        // Must overtrump when trump isn't the lead suit
        if (leadSuit != trumpSuitName && card.Suit == trumpSuitName)
        {
            var highestTrumpInTrick = trick
                .Where(t => t.Card.Suit == trumpSuitName)
                .Select(t => CardStrength(t.Card))
                .DefaultIfEmpty(0)
                .Max();

            if (highestTrumpInTrick > 0 && CardStrength(card) < highestTrumpInTrick)
            {
                bool hasHigherTrump = hand.Any(c => c.Suit == trumpSuitName && CardStrength(c) > highestTrumpInTrick);
                if (hasHigherTrump)
                    return (false, "Must play a higher trump card");
            }
        }

        return (true, null);
    }

    /// <summary>
    /// Returns the team index (0 or 1) for a given seat.
    /// Team 0: seats 0 and 2 (partners across)
    /// Team 1: seats 1 and 3 (partners across)
    /// </summary>
    public static int GetTeam(int seat) => seat % 2;

    public static string Serialize<T>(T obj) => JsonSerializer.Serialize(obj, Json.Options);
    public static T Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json, Json.Options)!;
}

public record TrickPlay(int Seat, Card Card);

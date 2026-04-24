using CardGame.API.Services;

namespace CardGame.Tests;

public class GameServiceTests
{
    [Fact]
    public void CreateDeck_Returns32Cards()
    {
        var deck = GameService.CreateDeck();
        Assert.Equal(32, deck.Count);
    }

    [Fact]
    public void CreateDeck_Has8CardsPerSuit()
    {
        var deck = GameService.CreateDeck();
        Assert.Equal(8, deck.Count(c => c.Suit == "Hearts"));
        Assert.Equal(8, deck.Count(c => c.Suit == "Diamonds"));
        Assert.Equal(8, deck.Count(c => c.Suit == "Clubs"));
        Assert.Equal(8, deck.Count(c => c.Suit == "Spades"));
    }

    [Fact]
    public void CreateDeck_CorrectPointValues()
    {
        var deck = GameService.CreateDeck();
        var ten = deck.First(c => c.Rank == "10" && c.Suit == "Hearts");
        var ace = deck.First(c => c.Rank == "Ace" && c.Suit == "Hearts");
        var king = deck.First(c => c.Rank == "King" && c.Suit == "Hearts");
        var queen = deck.First(c => c.Rank == "Queen" && c.Suit == "Hearts");
        var jack = deck.First(c => c.Rank == "Jack" && c.Suit == "Hearts");
        var seven = deck.First(c => c.Rank == "7" && c.Suit == "Hearts");

        Assert.Equal(5, ten.Value);
        Assert.Equal(4, ace.Value);
        Assert.Equal(3, king.Value);
        Assert.Equal(2, queen.Value);
        Assert.Equal(1, jack.Value);
        Assert.Equal(0, seven.Value);
    }

    [Fact]
    public void TotalDeckPoints_Equals60()
    {
        var deck = GameService.CreateDeck();
        Assert.Equal(60, deck.Sum(c => c.Value));
    }

    [Fact]
    public void Shuffle_ReturnsSameCards()
    {
        var deck = GameService.CreateDeck();
        var shuffled = GameService.Shuffle(deck);
        Assert.Equal(32, shuffled.Count);
        Assert.All(deck, card => Assert.Contains(shuffled, c => c.Suit == card.Suit && c.Rank == card.Rank));
    }

    [Fact]
    public void Deal_Gives8CardsEach()
    {
        var deck = GameService.Shuffle(GameService.CreateDeck());
        var hands = GameService.Deal(deck);
        Assert.Equal(4, hands.Count);
        Assert.All(hands.Values, hand => Assert.Equal(8, hand.Count));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 0)]
    [InlineData(3, 1)]
    public void GetTeam_ReturnsCorrectTeam(int seat, int expectedTeam)
    {
        Assert.Equal(expectedTeam, GameService.GetTeam(seat));
    }

    [Fact]
    public void DetermineTrickWinner_HighestLeadSuitWins()
    {
        var trick = new List<(int Seat, Card Card)>
        {
            (0, new Card("Hearts", "7", 0)),
            (1, new Card("Hearts", "Ace", 4)),
            (2, new Card("Hearts", "King", 3)),
            (3, new Card("Hearts", "10", 5)),
        };
        // Trump is Clubs (2), so only Hearts matter — 10 is strongest (Manille)
        Assert.Equal(3, GameService.DetermineTrickWinner(trick, 2));
    }

    [Fact]
    public void DetermineTrickWinner_TrumpBeatsLeadSuit()
    {
        var trick = new List<(int Seat, Card Card)>
        {
            (0, new Card("Hearts", "10", 5)),
            (1, new Card("Clubs", "7", 0)),  // Trump (Clubs=2), even lowest trump wins
            (2, new Card("Hearts", "Ace", 4)),
            (3, new Card("Hearts", "King", 3)),
        };
        Assert.Equal(1, GameService.DetermineTrickWinner(trick, 2));
    }

    [Fact]
    public void DetermineTrickWinner_HighestTrumpWins()
    {
        var trick = new List<(int Seat, Card Card)>
        {
            (0, new Card("Hearts", "10", 5)),
            (1, new Card("Clubs", "7", 0)),
            (2, new Card("Clubs", "10", 5)),  // Higher trump
            (3, new Card("Hearts", "Ace", 4)),
        };
        Assert.Equal(2, GameService.DetermineTrickWinner(trick, 2));
    }

    [Fact]
    public void DetermineTrickWinner_OffSuitLoses()
    {
        var trick = new List<(int Seat, Card Card)>
        {
            (0, new Card("Hearts", "7", 0)),
            (1, new Card("Diamonds", "10", 5)),  // Off-suit, doesn't count
            (2, new Card("Hearts", "8", 0)),
            (3, new Card("Spades", "10", 5)),     // Off-suit, doesn't count
        };
        // Trump is Clubs (2), only Hearts matter — seat 2 has higher Heart
        Assert.Equal(2, GameService.DetermineTrickWinner(trick, 2));
    }

    [Fact]
    public void ValidatePlay_LeadCanPlayAnything()
    {
        var hand = new List<Card> { new("Hearts", "7", 0), new("Clubs", "Ace", 4) };
        var trick = new List<TrickPlay>();
        var (valid, _) = GameService.ValidatePlay(new Card("Clubs", "Ace", 4), hand, trick, 0, 0);
        Assert.True(valid);
    }

    [Fact]
    public void ValidatePlay_MustFollowSuit()
    {
        var hand = new List<Card> { new("Hearts", "7", 0), new("Clubs", "Ace", 4) };
        var trick = new List<TrickPlay> { new(0, new Card("Hearts", "10", 5)) };
        var (valid, error) = GameService.ValidatePlay(new Card("Clubs", "Ace", 4), hand, trick, 2, 1);
        Assert.False(valid);
        Assert.Equal("Must follow lead suit", error);
    }

    [Fact]
    public void ValidatePlay_CanFollowSuit()
    {
        var hand = new List<Card> { new("Hearts", "7", 0), new("Clubs", "Ace", 4) };
        var trick = new List<TrickPlay> { new(0, new Card("Hearts", "10", 5)) };
        var (valid, _) = GameService.ValidatePlay(new Card("Hearts", "7", 0), hand, trick, 2, 1);
        Assert.True(valid);
    }

    [Fact]
    public void ValidatePlay_MustPlayTrumpWhenCantFollowSuit()
    {
        var hand = new List<Card> { new("Diamonds", "7", 0), new("Clubs", "Ace", 4) };
        var trick = new List<TrickPlay> { new(0, new Card("Hearts", "10", 5)) };
        // Trump is Clubs (2), player has no Hearts but has Clubs — must play Clubs
        var (valid, error) = GameService.ValidatePlay(new Card("Diamonds", "7", 0), hand, trick, 2, 1);
        Assert.False(valid);
        Assert.Equal("Must play trump when you can't follow suit", error);
    }

    [Fact]
    public void ValidatePlay_PartnerWinning_NoNeedToTrump()
    {
        // Seat 0 leads Hearts 10, Seat 1 plays — partner (seat 0) is winning
        // Seat 2's turn (partner of seat 0), but let's test seat 1
        // Seat 0 leads, Seat 1 is opponent. If seat 0 is winning, seat 1 must still trump.
        // Let's test: seat 0 leads, seat 1 plays off suit. Seat 2 (partner of 0) — partner is winning.
        var hand = new List<Card> { new("Diamonds", "7", 0), new("Clubs", "Ace", 4) };
        var trick = new List<TrickPlay>
        {
            new(0, new Card("Hearts", "10", 5)),
            new(1, new Card("Spades", "7", 0)),
        };
        // Seat 2 (team 0, partner of seat 0) — seat 0 is winning
        // Trump is Clubs. Seat 2 has no Hearts. Partner winning, so no need to trump.
        var (valid, _) = GameService.ValidatePlay(new Card("Diamonds", "7", 0), hand, trick, 2, 2);
        Assert.True(valid);
    }

    [Fact]
    public void ValidatePlay_MustOvertrump()
    {
        var hand = new List<Card> { new("Clubs", "7", 0), new("Clubs", "10", 5) };
        var trick = new List<TrickPlay>
        {
            new(0, new Card("Hearts", "Ace", 4)),
            new(1, new Card("Clubs", "Ace", 4)),  // Played trump Ace
        };
        // Seat 2 plays trump 7, but has trump 10 which is higher — must overtrump
        var (valid, error) = GameService.ValidatePlay(new Card("Clubs", "7", 0), hand, trick, 2, 2);
        Assert.False(valid);
        Assert.Equal("Must play a higher trump card", error);
    }

    [Fact]
    public void ValidatePlay_CanPlayLowerTrumpIfNoHigher()
    {
        var hand = new List<Card> { new("Clubs", "7", 0) };
        var trick = new List<TrickPlay>
        {
            new(0, new Card("Hearts", "Ace", 4)),
            new(1, new Card("Clubs", "10", 5)),  // Played trump 10 (highest)
        };
        // Seat 2 only has Clubs 7 — no higher trump available, can play lower
        var (valid, _) = GameService.ValidatePlay(new Card("Clubs", "7", 0), hand, trick, 2, 2);
        Assert.True(valid);
    }

    [Fact]
    public void Serialize_Deserialize_RoundTrips()
    {
        var scores = new Dictionary<int, int> { [0] = 42, [1] = 58 };
        var json = GameService.Serialize(scores);
        var result = GameService.Deserialize<Dictionary<int, int>>(json);
        Assert.Equal(42, result[0]);
        Assert.Equal(58, result[1]);
    }

    [Theory]
    [InlineData("Hearts", 0)]
    [InlineData("Diamonds", 1)]
    [InlineData("Clubs", 2)]
    [InlineData("Spades", 3)]
    public void GetSuitName_And_GetSuitIndex_AreConsistent(string suit, int index)
    {
        Assert.Equal(suit, GameService.GetSuitName(index));
        Assert.Equal(index, GameService.GetSuitIndex(suit));
    }
}

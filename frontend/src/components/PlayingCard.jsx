const suitSymbols = {
  Hearts: '♥',
  Diamonds: '♦',
  Clubs: '♣',
  Spades: '♠',
};

const suitColors = {
  Hearts: '#e74c3c',
  Diamonds: '#e74c3c',
  Clubs: '#2c3e50',
  Spades: '#2c3e50',
};

export default function PlayingCard({ card, onClick, playable, small }) {
  const symbol = suitSymbols[card.suit] || '';
  const color = suitColors[card.suit] || '#000';

  return (
    <div
      className={`playing-card ${small ? 'small' : ''} ${playable ? 'playable' : ''}`}
      style={{ color }}
      onClick={playable ? onClick : undefined}
    >
      <div className="card-corner top-left">
        <div className="card-rank">{card.rank}</div>
        <div className="card-suit">{symbol}</div>
      </div>
      <div className="card-center">{symbol}</div>
      <div className="card-corner bottom-right">
        <div className="card-rank">{card.rank}</div>
        <div className="card-suit">{symbol}</div>
      </div>
    </div>
  );
}

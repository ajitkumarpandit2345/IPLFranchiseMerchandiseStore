import type { ProductType } from '../api/types';
import { getTeamTheme } from '../utils/teamTheme';

interface ProductArtworkProps {
  franchise: string;
  type: ProductType;
  isLimitedEdition?: boolean;
  size?: 'card' | 'detail';
}

export function ProductArtwork({
  franchise,
  type,
  isLimitedEdition = false,
  size = 'card',
}: ProductArtworkProps) {
  const theme = getTeamTheme(franchise);

  return (
    <div
      className={size === 'detail' ? 'artwork-box artwork-box-detail' : 'artwork-box'}
      style={{
        background: `linear-gradient(135deg, ${theme.primary} 0%, ${theme.secondary} 100%)`,
      }}
      aria-hidden="true"
    >
      <span className="artwork-code">{theme.code}</span>
      {isLimitedEdition ? <span className="artwork-limited">LIMITED</span> : null}
      <svg
        viewBox="0 0 120 90"
        className={size === 'detail' ? 'artwork-svg artwork-svg-detail' : 'artwork-svg'}
        fill="none"
      >
        {type === 'Jersey' ? (
          <path
            d="M35 16 L48 12 Q60 22 72 12 L85 16 L102 34 L90 46 L82 38 L82 76 L38 76 L38 38 L30 46 L18 34 Z"
            fill="rgba(255,255,255,0.18)"
            stroke="rgba(255,255,255,0.9)"
            strokeWidth="2.5"
            strokeLinejoin="round"
          />
        ) : type === 'Cap' ? (
          <g stroke="rgba(255,255,255,0.9)" strokeWidth="2.5" strokeLinejoin="round">
            <path d="M26 52 C26 28, 44 20, 60 20 C76 20, 90 28, 90 52 Z" fill="rgba(255,255,255,0.18)" />
            <path d="M22 52 Q64 46 106 58 Q74 64 22 52 Z" fill="rgba(255,255,255,0.28)" />
          </g>
        ) : type === 'Flag' ? (
          <g stroke="rgba(255,255,255,0.9)" strokeWidth="2.5" strokeLinejoin="round">
            <line x1="30" y1="14" x2="30" y2="78" strokeLinecap="round" />
            <path d="M32 18 Q56 12 76 20 Q92 26 100 18 L100 50 Q84 58 64 50 Q46 44 32 50 Z" fill="rgba(255,255,255,0.2)" />
          </g>
        ) : type === 'SignedPhotograph' ? (
          <g stroke="rgba(255,255,255,0.9)" strokeWidth="2.5">
            <rect x="26" y="14" width="68" height="62" rx="6" fill="rgba(255,255,255,0.16)" />
            <circle cx="60" cy="36" r="10" fill="rgba(255,255,255,0.24)" />
            <path d="M40 62 Q60 50 80 62" strokeLinecap="round" />
          </g>
        ) : (
          <g stroke="rgba(255,255,255,0.9)" strokeWidth="2.5">
            <polygon points="60,14 73,36 98,40 80,58 84,82 60,70 36,82 40,58 22,40 47,36" fill="rgba(255,255,255,0.18)" />
          </g>
        )}
      </svg>
    </div>
  );
}

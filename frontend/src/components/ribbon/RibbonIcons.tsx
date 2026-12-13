export type RibbonIconName =
  | 'studio'
  | 'project'
  | 'preset'
  | 'apu'
  | 'catalog'
  | 'currency'
  | 'index'
  | 'certificate'
  | 'gantt'
  | 'histogram'
  | 'curve'
  | 'exportPdf'
  | 'exportXls'
  | 'calculator'
  | 'refresh'
  | 'plus'
  | 'logout';

interface RibbonIconProps {
  name: RibbonIconName;
}

export function RibbonIcon({ name }: RibbonIconProps) {
  const shared = {
    width: 18,
    height: 18,
    viewBox: '0 0 20 20',
    fill: 'none',
    stroke: 'currentColor',
    strokeWidth: 1.5,
    strokeLinecap: 'square' as const,
    strokeLinejoin: 'miter' as const,
    'aria-hidden': true as const,
  };

  switch (name) {
    case 'studio':
      return (
        <svg {...shared}>
          <rect x="2" y="3" width="16" height="14" />
          <line x1="2" y1="8" x2="18" y2="8" />
          <line x1="8" y1="8" x2="8" y2="17" />
        </svg>
      );
    case 'project':
      return (
        <svg {...shared}>
          <polygon points="2,4 8,4 10,6 18,6 18,16 2,16" />
          <line x1="6" y1="11" x2="14" y2="11" />
        </svg>
      );
    case 'preset':
      return (
        <svg {...shared}>
          <rect x="2" y="2" width="10" height="10" />
          <polyline points="12,7 18,7 18,18 7,18 7,12" />
        </svg>
      );
    case 'apu':
      return (
        <svg {...shared}>
          <rect x="2" y="2" width="16" height="16" />
          <line x1="2" y1="7" x2="18" y2="7" />
          <line x1="2" y1="12" x2="18" y2="12" />
          <line x1="10" y1="7" x2="10" y2="18" />
        </svg>
      );
    case 'catalog':
      return (
        <svg {...shared}>
          <rect x="3" y="2" width="14" height="16" />
          <line x1="7" y1="2" x2="7" y2="18" />
          <line x1="10" y1="7" x2="14" y2="7" />
          <line x1="10" y1="11" x2="14" y2="11" />
        </svg>
      );
    case 'currency':
      return (
        <svg {...shared}>
          <rect x="2" y="4" width="16" height="12" />
          <line x1="10" y1="6" x2="10" y2="14" />
          <polyline points="12,8 8,8 8,10 12,10 12,12 8,12" />
        </svg>
      );
    case 'index':
      return (
        <svg {...shared}>
          <polyline points="2,16 2,3" />
          <polyline points="2,16 18,16" />
          <polyline points="5,13 9,9 12,11 17,5" />
        </svg>
      );
    case 'certificate':
      return (
        <svg {...shared}>
          <rect x="3" y="2" width="14" height="16" />
          <line x1="6" y1="6" x2="14" y2="6" />
          <line x1="6" y1="10" x2="14" y2="10" />
          <polyline points="6,14 9,16 14,12" />
        </svg>
      );
    case 'gantt':
      return (
        <svg {...shared}>
          <line x1="2" y1="3" x2="2" y2="17" />
          <rect x="4" y="4" width="7" height="3" />
          <rect x="7" y="9" width="8" height="3" />
          <rect x="11" y="14" width="7" height="3" />
        </svg>
      );
    case 'histogram':
      return (
        <svg {...shared}>
          <line x1="2" y1="17" x2="18" y2="17" />
          <rect x="3" y="10" width="3" height="7" />
          <rect x="8" y="5" width="3" height="12" />
          <rect x="13" y="8" width="3" height="9" />
        </svg>
      );
    case 'curve':
      return (
        <svg {...shared}>
          <line x1="2" y1="17" x2="18" y2="17" />
          <line x1="2" y1="3" x2="2" y2="17" />
          <polyline points="3,16 7,15 11,11 15,6 18,4" />
        </svg>
      );
    case 'exportPdf':
      return (
        <svg {...shared}>
          <polygon points="4,2 13,2 16,5 16,18 4,18" />
          <polyline points="13,2 13,5 16,5" />
          <line x1="7" y1="10" x2="13" y2="10" />
          <line x1="7" y1="14" x2="11" y2="14" />
        </svg>
      );
    case 'exportXls':
      return (
        <svg {...shared}>
          <rect x="2" y="3" width="16" height="14" />
          <line x1="8" y1="3" x2="8" y2="17" />
          <line x1="13" y1="3" x2="13" y2="17" />
          <line x1="2" y1="8" x2="18" y2="8" />
          <line x1="2" y1="13" x2="18" y2="13" />
        </svg>
      );
    case 'calculator':
      return (
        <svg {...shared}>
          <rect x="3" y="2" width="14" height="16" />
          <rect x="6" y="5" width="8" height="3" />
          <line x1="6" y1="11" x2="8" y2="11" />
          <line x1="12" y1="11" x2="14" y2="11" />
          <line x1="6" y1="15" x2="8" y2="15" />
          <line x1="12" y1="15" x2="14" y2="15" />
        </svg>
      );
    case 'refresh':
      return (
        <svg {...shared}>
          <polyline points="16,4 16,9 11,9" />
          <polyline points="4,16 4,11 9,11" />
          <polyline points="16,9 13,5 7,5 4,8" />
          <polyline points="4,11 7,15 13,15 16,12" />
        </svg>
      );
    case 'plus':
      return (
        <svg {...shared}>
          <rect x="2" y="2" width="16" height="16" />
          <line x1="10" y1="6" x2="10" y2="14" />
          <line x1="6" y1="10" x2="14" y2="10" />
        </svg>
      );
    case 'logout':
      return (
        <svg {...shared}>
          <polyline points="11,3 3,3 3,17 11,17" />
          <line x1="8" y1="10" x2="17" y2="10" />
          <polyline points="14,7 17,10 14,13" />
        </svg>
      );
  }
}

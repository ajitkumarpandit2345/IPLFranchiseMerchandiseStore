export interface TeamTheme {
  code: string;
  primary: string;
  secondary: string;
  textOnPrimary: string;
}

const TEAM_THEMES: Record<string, TeamTheme> = {
  'Chennai Super Kings': { code: 'CSK', primary: '#F59E0B', secondary: '#1D4ED8', textOnPrimary: '#0F172A' },
  'Delhi Capitals': { code: 'DC', primary: '#1D4ED8', secondary: '#DC2626', textOnPrimary: '#FFFFFF' },
  'Gujarat Titans': { code: 'GT', primary: '#0F2557', secondary: '#D4AF37', textOnPrimary: '#FFFFFF' },
  'Kolkata Knight Riders': { code: 'KKR', primary: '#3B0764', secondary: '#F59E0B', textOnPrimary: '#FFFFFF' },
  'Lucknow Super Giants': { code: 'LSG', primary: '#0284C7', secondary: '#F97316', textOnPrimary: '#FFFFFF' },
  'Mumbai Indians': { code: 'MI', primary: '#004BA0', secondary: '#D1AB3E', textOnPrimary: '#FFFFFF' },
  'Punjab Kings': { code: 'PBKS', primary: '#B91C1C', secondary: '#F59E0B', textOnPrimary: '#FFFFFF' },
  'Rajasthan Royals': { code: 'RR', primary: '#DB2777', secondary: '#1E3A8A', textOnPrimary: '#FFFFFF' },
  'Royal Challengers Bengaluru': { code: 'RCB', primary: '#991B1B', secondary: '#111827', textOnPrimary: '#FFFFFF' },
  'Sunrisers Hyderabad': { code: 'SRH', primary: '#EA580C', secondary: '#111827', textOnPrimary: '#FFFFFF' },
};

const DEFAULT_THEME: TeamTheme = {
  code: 'IPL',
  primary: '#0B1633',
  secondary: '#F59E0B',
  textOnPrimary: '#FFFFFF',
};

export function getTeamTheme(franchiseName?: string | null): TeamTheme {
  if (!franchiseName) return DEFAULT_THEME;
  return TEAM_THEMES[franchiseName] ?? DEFAULT_THEME;
}

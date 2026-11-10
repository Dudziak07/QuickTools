import { Sun, Moon, Monitor } from 'lucide-react';
import { Language, translations } from '../i18n/translations';

export type Theme = 'system' | 'dark' | 'light';

interface HeaderProps {
  language: Language;
  onLanguageChange: (lang: Language) => void;
  theme: Theme;
  onThemeChange: (theme: Theme) => void;
}

export function Header({ language, onLanguageChange, theme, onThemeChange }: HeaderProps) {
  const t = translations[language];

  return (
    <header className="header" style={{ position: 'relative' }}>
      <div style={{ position: 'absolute', right: 0, top: 0, display: 'flex', gap: '0.5rem', alignItems: 'center' }}>
        {/* Theme Switcher */}
        <div style={{ display: 'flex', gap: '0.15rem', background: 'var(--bg-secondary)', padding: '0.2rem', borderRadius: '9999px', border: '1px solid var(--border)' }}>
          <button
            className={`tab-btn ${theme === 'dark' ? 'active' : ''}`}
            style={{ padding: '0.25rem 0.45rem', fontSize: '0.75rem', border: 'none', background: theme === 'dark' ? 'var(--accent)' : 'transparent', color: theme === 'dark' ? 'var(--btn-primary-text)' : 'var(--text-muted)' }}
            onClick={() => onThemeChange('dark')}
            title={t.theme?.dark || 'Dark'}
          >
            <Moon size={14} />
          </button>
          <button
            className={`tab-btn ${theme === 'light' ? 'active' : ''}`}
            style={{ padding: '0.25rem 0.45rem', fontSize: '0.75rem', border: 'none', background: theme === 'light' ? 'var(--accent)' : 'transparent', color: theme === 'light' ? 'var(--btn-primary-text)' : 'var(--text-muted)' }}
            onClick={() => onThemeChange('light')}
            title={t.theme?.light || 'Light'}
          >
            <Sun size={14} />
          </button>
          <button
            className={`tab-btn ${theme === 'system' ? 'active' : ''}`}
            style={{ padding: '0.25rem 0.45rem', fontSize: '0.75rem', border: 'none', background: theme === 'system' ? 'var(--accent)' : 'transparent', color: theme === 'system' ? 'var(--btn-primary-text)' : 'var(--text-muted)' }}
            onClick={() => onThemeChange('system')}
            title={t.theme?.system || 'System'}
          >
            <Monitor size={14} />
          </button>
        </div>

        {/* Language Switcher */}
        <div style={{ display: 'flex', gap: '0.15rem', background: 'var(--bg-secondary)', padding: '0.2rem', borderRadius: '9999px', border: '1px solid var(--border)' }}>
          <button
            className={`tab-btn ${language === 'pl' ? 'active' : ''}`}
            style={{ padding: '0.25rem 0.55rem', fontSize: '0.8rem', border: 'none', background: language === 'pl' ? 'var(--accent)' : 'transparent', color: language === 'pl' ? 'var(--btn-primary-text)' : 'var(--text-muted)' }}
            onClick={() => onLanguageChange('pl')}
            title="Polski"
          >
            PL
          </button>
          <button
            className={`tab-btn ${language === 'en' ? 'active' : ''}`}
            style={{ padding: '0.25rem 0.55rem', fontSize: '0.8rem', border: 'none', background: language === 'en' ? 'var(--accent)' : 'transparent', color: language === 'en' ? 'var(--btn-primary-text)' : 'var(--text-muted)' }}
            onClick={() => onLanguageChange('en')}
            title="English"
          >
            EN
          </button>
        </div>
      </div>

      <h1>{t.appTitle}</h1>
      <p>{t.appSubtitle}</p>
    </header>
  );
}

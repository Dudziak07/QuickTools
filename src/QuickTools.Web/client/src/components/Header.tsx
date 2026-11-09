import { Language, translations } from '../i18n/translations';

interface HeaderProps {
  language: Language;
  onLanguageChange: (lang: Language) => void;
}

export function Header({ language, onLanguageChange }: HeaderProps) {
  const t = translations[language];

  return (
    <header className="header" style={{ position: 'relative' }}>
      <div style={{ position: 'absolute', right: 0, top: 0, display: 'flex', gap: '0.25rem' }}>
        <button
          className={`tab-btn ${language === 'pl' ? 'active' : ''}`}
          style={{ padding: '0.3rem 0.75rem', fontSize: '0.8rem' }}
          onClick={() => onLanguageChange('pl')}
          title="Polski"
        >
          PL
        </button>
        <button
          className={`tab-btn ${language === 'en' ? 'active' : ''}`}
          style={{ padding: '0.3rem 0.75rem', fontSize: '0.8rem' }}
          onClick={() => onLanguageChange('en')}
          title="English"
        >
          EN
        </button>
      </div>

      <h1>{t.appTitle}</h1>
      <p>{t.appSubtitle}</p>
    </header>
  );
}

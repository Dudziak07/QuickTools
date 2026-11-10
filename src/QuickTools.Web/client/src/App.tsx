import { useState, useEffect } from 'react';
import { FileArchive, Image as ImageIcon, FileText } from 'lucide-react';
import { Language, translations } from './i18n/translations';
import { Header, Theme } from './components/Header';
import { CompressorTab } from './components/tabs/CompressorTab';
import { ConverterTab } from './components/tabs/ConverterTab';
import { PdfTab } from './components/tabs/PdfTab';

type Tab = 'compress' | 'convert' | 'pdf';

export default function App() {
  const [language, setLanguage] = useState<Language>(() => {
    const saved = localStorage.getItem('quicktools_lang');
    if (saved === 'pl' || saved === 'en') return saved;
    return navigator.language.startsWith('pl') ? 'pl' : 'en';
  });

  const [theme, setTheme] = useState<Theme>(() => {
    const saved = localStorage.getItem('quicktools_theme');
    if (saved === 'dark' || saved === 'light' || saved === 'system') return saved;
    return 'system';
  });

  const [activeTab, setActiveTab] = useState<Tab>('compress');
  const t = translations[language];

  useEffect(() => {
    localStorage.setItem('quicktools_lang', language);
  }, [language]);

  useEffect(() => {
    localStorage.setItem('quicktools_theme', theme);
    const media = window.matchMedia('(prefers-color-scheme: dark)');

    const applyTheme = () => {
      const resolved = theme === 'system' ? (media.matches ? 'dark' : 'light') : theme;
      document.documentElement.setAttribute('data-theme', resolved);
    };

    applyTheme();
    media.addEventListener('change', applyTheme);
    return () => media.removeEventListener('change', applyTheme);
  }, [theme]);

  return (
    <div className="container">
      <Header
        language={language}
        onLanguageChange={setLanguage}
        theme={theme}
        onThemeChange={setTheme}
      />

      {/* Main Tab Navigation */}
      <nav className="tabs">
        <button
          className={`tab-btn ${activeTab === 'compress' ? 'active' : ''}`}
          onClick={() => setActiveTab('compress')}
        >
          <FileArchive size={18} /> {t.tabs.compress}
        </button>

        <button
          className={`tab-btn ${activeTab === 'convert' ? 'active' : ''}`}
          onClick={() => setActiveTab('convert')}
        >
          <ImageIcon size={18} /> {t.tabs.convert}
        </button>

        <button
          className={`tab-btn ${activeTab === 'pdf' ? 'active' : ''}`}
          onClick={() => setActiveTab('pdf')}
        >
          <FileText size={18} /> {t.tabs.pdf}
        </button>
      </nav>

      {/* Tab Contents */}
      {activeTab === 'compress' && <CompressorTab language={language} />}
      {activeTab === 'convert' && <ConverterTab language={language} />}
      {activeTab === 'pdf' && <PdfTab language={language} />}
    </div>
  );
}

import { useState, useEffect } from 'react';
import { Language } from './i18n/translations';
import { Sidebar, Tab, Theme } from './components/Sidebar';
import { CommandPalette } from './components/CommandPalette';
import { CompressorTab } from './components/tabs/CompressorTab';
import { ConverterTab } from './components/tabs/ConverterTab';
import { PdfTab, PdfAction } from './components/tabs/PdfTab';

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
  const [pdfAction, setPdfAction] = useState<PdfAction>('merge');
  const [isCmdOpen, setIsCmdOpen] = useState(false);
  const [appVersion, setAppVersion] = useState<string>('1.1.0');

  useEffect(() => {
    let active = true;
    fetch('/api/health')
      .then((res) => (res.ok ? res.json() : null))
      .then((data) => {
        if (active && data && typeof data.version === 'string' && data.version.trim()) {
          setAppVersion(data.version.trim());
        }
      })
      .catch(() => {
        // Ignore health check errors when offline or during static preview
      });
    return () => {
      active = false;
    };
  }, []);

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

  useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
        e.preventDefault();
        setIsCmdOpen((prev) => !prev);
      }
    };
    window.addEventListener('keydown', handleKeyDown);
    return () => window.removeEventListener('keydown', handleKeyDown);
  }, []);

  return (
    <div className="app-shell">
      <Sidebar
        activeTab={activeTab}
        onTabChange={setActiveTab}
        language={language}
        onLanguageChange={setLanguage}
        theme={theme}
        onThemeChange={setTheme}
        appVersion={appVersion}
        onOpenCommandPalette={() => setIsCmdOpen(true)}
      />

      <main className="main-area">
        {activeTab === 'compress' && <CompressorTab language={language} />}
        {activeTab === 'convert' && <ConverterTab language={language} />}
        {activeTab === 'pdf' && (
          <PdfTab
            language={language}
            activeAction={pdfAction}
            onActionChange={setPdfAction}
          />
        )}
      </main>

      <CommandPalette
        isOpen={isCmdOpen}
        onClose={() => setIsCmdOpen(false)}
        language={language}
        onSelectTab={setActiveTab}
        onSelectPdfAction={setPdfAction}
        onThemeChange={setTheme}
        onLanguageChange={setLanguage}
      />
    </div>
  );
}

import { useState, useEffect } from 'react';
import { FileArchive, Image as ImageIcon, FileText } from 'lucide-react';
import { Language, translations } from './i18n/translations';
import { Header } from './components/Header';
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

  const [activeTab, setActiveTab] = useState<Tab>('compress');
  const t = translations[language];

  useEffect(() => {
    localStorage.setItem('quicktools_lang', language);
  }, [language]);

  return (
    <div className="container">
      <Header language={language} onLanguageChange={setLanguage} />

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

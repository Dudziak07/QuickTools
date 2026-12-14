import {
  FileArchive,
  Image as ImageIcon,
  FileText,
  Search,
  Sun,
  Moon,
  Monitor,
} from 'lucide-react';
import { Language, translations } from '../i18n/translations';

export type Theme = 'system' | 'dark' | 'light';
export type Tab = 'compress' | 'convert' | 'pdf';

interface SidebarProps {
  activeTab: Tab;
  onTabChange: (tab: Tab) => void;
  language: Language;
  onLanguageChange: (lang: Language) => void;
  theme: Theme;
  onThemeChange: (theme: Theme) => void;
  appVersion: string;
  onOpenCommandPalette: () => void;
}

export function Sidebar({
  activeTab,
  onTabChange,
  language,
  onLanguageChange,
  theme,
  onThemeChange,
  appVersion,
  onOpenCommandPalette,
}: SidebarProps) {
  const t = translations[language];

  const navItems: { id: Tab; label: string; icon: typeof FileArchive }[] = [
    { id: 'compress', label: t.tabs.compress, icon: FileArchive },
    { id: 'convert', label: t.tabs.convert, icon: ImageIcon },
    { id: 'pdf', label: t.tabs.pdf, icon: FileText },
  ];

  return (
    <>
      {/* Desktop Sidebar */}
      <aside className="sidebar" aria-label="Main navigation">
        <div className="sidebar-brand">
          <img src="/logo.png" alt="QuickTools" className="brand-logo" />
          <div>
            <div className="brand-title">{t.appTitle}</div>
            <div className="brand-subtitle">{t.appSubtitle}</div>
          </div>
        </div>

        <button
          type="button"
          className="cmd-trigger-btn"
          onClick={onOpenCommandPalette}
        >
          <span className="cmd-trigger-left">
            <Search size={14} />
            <span>{t.commandPalette.trigger}</span>
          </span>
          <kbd className="kbd-badge">Ctrl K</kbd>
        </button>

        <nav className="sidebar-nav">
          {navItems.map(({ id, label, icon: Icon }) => (
            <button
              key={id}
              type="button"
              className={`nav-item ${activeTab === id ? 'active' : ''}`}
              onClick={() => onTabChange(id)}
            >
              <Icon size={17} />
              <span>{label}</span>
            </button>
          ))}
        </nav>

        <div className="sidebar-footer">
          <div className="sidebar-controls-row">
            <div className="segmented-control" role="group" aria-label="Theme">
              <button
                type="button"
                className={`segmented-btn ${theme === 'dark' ? 'active' : ''}`}
                onClick={() => onThemeChange('dark')}
                title={t.theme.dark}
              >
                <Moon size={13} />
              </button>
              <button
                type="button"
                className={`segmented-btn ${theme === 'light' ? 'active' : ''}`}
                onClick={() => onThemeChange('light')}
                title={t.theme.light}
              >
                <Sun size={13} />
              </button>
              <button
                type="button"
                className={`segmented-btn ${theme === 'system' ? 'active' : ''}`}
                onClick={() => onThemeChange('system')}
                title={t.theme.system}
              >
                <Monitor size={13} />
              </button>
            </div>

            <div className="segmented-control" role="group" aria-label="Language">
              <button
                type="button"
                className={`segmented-btn ${language === 'pl' ? 'active' : ''}`}
                onClick={() => onLanguageChange('pl')}
              >
                PL
              </button>
              <button
                type="button"
                className={`segmented-btn ${language === 'en' ? 'active' : ''}`}
                onClick={() => onLanguageChange('en')}
              >
                EN
              </button>
            </div>
          </div>

          <div className="sidebar-meta">
            <span className="tabular-nums">QuickTools Web · v{appVersion}</span>
            <a
              href="https://github.com/Dudziak07/QuickTools"
              target="_blank"
              rel="noopener noreferrer"
            >
              GitHub
            </a>
          </div>
        </div>
      </aside>

      {/* Mobile Top Bar */}
      <header className="mobile-topbar">
        <div className="mobile-topbar-brand">
          <img src="/logo.png" alt="QuickTools" className="brand-logo" />
          <span className="brand-title">{t.appTitle}</span>
        </div>

        <div className="mobile-topbar-actions">
          <button
            type="button"
            className="icon-btn"
            onClick={onOpenCommandPalette}
            title={t.commandPalette.trigger}
            aria-label={t.commandPalette.trigger}
          >
            <Search size={16} />
          </button>

          <div className="segmented-control" role="group" aria-label="Theme">
            <button
              type="button"
              className={`segmented-btn ${theme === 'dark' ? 'active' : ''}`}
              onClick={() => onThemeChange('dark')}
              title={t.theme.dark}
            >
              <Moon size={13} />
            </button>
            <button
              type="button"
              className={`segmented-btn ${theme === 'light' ? 'active' : ''}`}
              onClick={() => onThemeChange('light')}
              title={t.theme.light}
            >
              <Sun size={13} />
            </button>
            <button
              type="button"
              className={`segmented-btn ${theme === 'system' ? 'active' : ''}`}
              onClick={() => onThemeChange('system')}
              title={t.theme.system}
            >
              <Monitor size={13} />
            </button>
          </div>

          <div className="segmented-control" role="group" aria-label="Language">
            <button
              type="button"
              className={`segmented-btn ${language === 'pl' ? 'active' : ''}`}
              onClick={() => onLanguageChange('pl')}
            >
              PL
            </button>
            <button
              type="button"
              className={`segmented-btn ${language === 'en' ? 'active' : ''}`}
              onClick={() => onLanguageChange('en')}
            >
              EN
            </button>
          </div>
        </div>
      </header>

      {/* Mobile Bottom Navigation */}
      <nav className="mobile-bottom-nav" aria-label="Mobile navigation">
        {navItems.map(({ id, label, icon: Icon }) => (
          <button
            key={id}
            type="button"
            className={`mobile-nav-btn ${activeTab === id ? 'active' : ''}`}
            onClick={() => onTabChange(id)}
          >
            <Icon size={18} />
            <span>{label}</span>
          </button>
        ))}
      </nav>
    </>
  );
}

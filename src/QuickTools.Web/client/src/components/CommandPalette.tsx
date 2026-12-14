import { useEffect, useMemo, useRef, useState } from 'react';
import {
  FileArchive,
  Image as ImageIcon,
  FileText,
  Search,
  Sun,
  Moon,
  Monitor,
  Languages,
} from 'lucide-react';
import { Language, translations } from '../i18n/translations';
import { Tab, Theme } from './Sidebar';
import { PdfAction } from './tabs/PdfTab';

interface CommandPaletteProps {
  isOpen: boolean;
  onClose: () => void;
  language: Language;
  onSelectTab: (tab: Tab) => void;
  onSelectPdfAction: (action: PdfAction) => void;
  onThemeChange: (theme: Theme) => void;
  onLanguageChange: (lang: Language) => void;
}

interface CommandItem {
  id: string;
  label: string;
  group: string;
  icon: typeof FileArchive;
  onExecute: () => void;
}

export function CommandPalette({
  isOpen,
  onClose,
  language,
  onSelectTab,
  onSelectPdfAction,
  onThemeChange,
  onLanguageChange,
}: CommandPaletteProps) {
  const [query, setQuery] = useState('');
  const [selectedIndex, setSelectedIndex] = useState(0);
  const inputRef = useRef<HTMLInputElement>(null);
  const t = translations[language];

  const commands = useMemo<CommandItem[]>(() => {
    const pdfActions: { id: PdfAction; label: string }[] = [
      { id: 'merge', label: t.pdf.actions.merge },
      { id: 'split', label: t.pdf.actions.split },
      { id: 'extract', label: t.pdf.actions.extract },
      { id: 'insert', label: t.pdf.actions.insert },
      { id: 'encrypt', label: t.pdf.actions.encrypt },
      { id: 'decrypt', label: t.pdf.actions.decrypt },
      { id: 'toImages', label: t.pdf.actions.toImages },
      { id: 'imagesToPdf', label: t.pdf.actions.imagesToPdf },
      { id: 'rotate', label: t.pdf.actions.rotate },
    ];

    return [
      {
        id: 'tool-compress',
        label: t.tabs.compress,
        group: t.commandPalette.groupTools,
        icon: FileArchive,
        onExecute: () => onSelectTab('compress'),
      },
      {
        id: 'tool-convert',
        label: t.tabs.convert,
        group: t.commandPalette.groupTools,
        icon: ImageIcon,
        onExecute: () => onSelectTab('convert'),
      },
      ...pdfActions.map((act) => ({
        id: `pdf-${act.id}`,
        label: `${t.tabs.pdf}: ${act.label}`,
        group: t.commandPalette.groupPdf,
        icon: FileText,
        onExecute: () => {
          onSelectTab('pdf');
          onSelectPdfAction(act.id);
        },
      })),
      {
        id: 'pref-theme-dark',
        label: t.commandPalette.switchThemeDark,
        group: t.commandPalette.groupPrefs,
        icon: Moon,
        onExecute: () => onThemeChange('dark'),
      },
      {
        id: 'pref-theme-light',
        label: t.commandPalette.switchThemeLight,
        group: t.commandPalette.groupPrefs,
        icon: Sun,
        onExecute: () => onThemeChange('light'),
      },
      {
        id: 'pref-theme-system',
        label: t.commandPalette.switchThemeSystem,
        group: t.commandPalette.groupPrefs,
        icon: Monitor,
        onExecute: () => onThemeChange('system'),
      },
      {
        id: 'pref-lang-pl',
        label: t.commandPalette.switchLangPl,
        group: t.commandPalette.groupPrefs,
        icon: Languages,
        onExecute: () => onLanguageChange('pl'),
      },
      {
        id: 'pref-lang-en',
        label: t.commandPalette.switchLangEn,
        group: t.commandPalette.groupPrefs,
        icon: Languages,
        onExecute: () => onLanguageChange('en'),
      },
    ];
  }, [language, onLanguageChange, onSelectPdfAction, onSelectTab, onThemeChange, t]);

  const filtered = useMemo(() => {
    const q = query.trim().toLowerCase();
    if (!q) return commands;
    return commands.filter(
      (cmd) =>
        cmd.label.toLowerCase().includes(q) ||
        cmd.group.toLowerCase().includes(q)
    );
  }, [commands, query]);

  useEffect(() => {
    if (isOpen) {
      setQuery('');
      setSelectedIndex(0);
      setTimeout(() => inputRef.current?.focus(), 0);
    }
  }, [isOpen]);

  useEffect(() => {
    setSelectedIndex(0);
  }, [query]);

  if (!isOpen) return null;

  const runItem = (item: CommandItem) => {
    item.onExecute();
    onClose();
  };

  const handleKeyDown = (e: React.KeyboardEvent) => {
    if (e.key === 'Escape') {
      e.preventDefault();
      onClose();
    } else if (e.key === 'ArrowDown') {
      e.preventDefault();
      if (filtered.length > 0) {
        setSelectedIndex((prev) => (prev + 1) % filtered.length);
      }
    } else if (e.key === 'ArrowUp') {
      e.preventDefault();
      if (filtered.length > 0) {
        setSelectedIndex((prev) => (prev - 1 + filtered.length) % filtered.length);
      }
    } else if (e.key === 'Enter') {
      e.preventDefault();
      const target = filtered[selectedIndex];
      if (target) runItem(target);
    }
  };

  return (
    <div className="cmd-overlay" onClick={onClose} role="dialog" aria-modal="true">
      <div
        className="cmd-dialog"
        onClick={(e) => e.stopPropagation()}
        onKeyDown={handleKeyDown}
      >
        <div className="cmd-input-row">
          <Search size={16} />
          <input
            ref={inputRef}
            type="text"
            className="cmd-input"
            placeholder={t.commandPalette.placeholder}
            value={query}
            onChange={(e) => setQuery(e.target.value)}
          />
          <kbd className="kbd-badge">ESC</kbd>
        </div>

        <div className="cmd-list">
          {filtered.length === 0 ? (
            <div className="cmd-empty">{t.commandPalette.noResults}</div>
          ) : (
            filtered.map((item, idx) => {
              const Icon = item.icon;
              return (
                <button
                  key={item.id}
                  type="button"
                  className={`cmd-item ${idx === selectedIndex ? 'selected' : ''}`}
                  onClick={() => runItem(item)}
                >
                  <span className="cmd-item-left">
                    <Icon size={15} />
                    <span>{item.label}</span>
                  </span>
                  <span className="cmd-item-group">{item.group}</span>
                </button>
              );
            })
          )}
        </div>
      </div>
    </div>
  );
}

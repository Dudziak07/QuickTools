import { useEffect, useState } from 'react';
import { Folder } from 'lucide-react';
import { Language, translations } from '../i18n/translations';

interface DirectSaveControlProps {
  language: Language;
  onConfigChange: (config: { enabled: boolean; destinationDir: string }) => void;
}

export function DirectSaveControl({ language, onConfigChange }: DirectSaveControlProps) {
  const [enabled, setEnabled] = useState<boolean>(() => {
    return localStorage.getItem('quicktools_use_direct_save') === 'true';
  });
  const [destinationDir, setDestinationDir] = useState<string>(() => {
    return localStorage.getItem('quicktools_dest_dir') || '';
  });

  const t = translations[language];

  useEffect(() => {
    localStorage.setItem('quicktools_use_direct_save', enabled.toString());
    onConfigChange({ enabled, destinationDir });
  }, [enabled, destinationDir, onConfigChange]);

  const handleDirChange = (val: string) => {
    setDestinationDir(val);
    localStorage.setItem('quicktools_dest_dir', val);
  };

  return (
    <div
      style={{
        marginTop: '1rem',
        marginBottom: '1rem',
        padding: '0.75rem 1rem',
        background: 'rgba(15, 23, 42, 0.4)',
        border: '1px solid var(--border)',
        borderRadius: '0.5rem',
      }}
    >
      <label
        style={{
          display: 'flex',
          alignItems: 'center',
          gap: '0.6rem',
          cursor: 'pointer',
          fontSize: '0.85rem',
          fontWeight: 600,
          color: 'var(--text-main)',
        }}
      >
        <input
          type="checkbox"
          checked={enabled}
          onChange={(e) => setEnabled(e.target.checked)}
          style={{ accentColor: 'var(--accent)', cursor: 'pointer' }}
        />
        <Folder size={16} color="var(--accent)" />
        <span>{t.common.directServerOutput}</span>
      </label>

      {enabled && (
        <div style={{ marginTop: '0.5rem' }}>
          <input
            type="text"
            className="form-control"
            placeholder={t.common.directServerPathPlaceholder}
            value={destinationDir}
            onChange={(e) => handleDirChange(e.target.value)}
            style={{ fontSize: '0.85rem' }}
          />
        </div>
      )}
    </div>
  );
}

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
    <div className="direct-save-box">
      <label className="checkbox-label">
        <input
          type="checkbox"
          className="checkbox-input"
          checked={enabled}
          onChange={(e) => setEnabled(e.target.checked)}
        />
        <Folder size={16} color="var(--accent)" />
        <span>{t.common.directServerOutput}</span>
      </label>

      {enabled && (
        <div className="direct-save-input-wrap">
          <input
            type="text"
            className="form-control"
            placeholder={t.common.directServerPathPlaceholder}
            value={destinationDir}
            onChange={(e) => handleDirChange(e.target.value)}
          />
        </div>
      )}
    </div>
  );
}

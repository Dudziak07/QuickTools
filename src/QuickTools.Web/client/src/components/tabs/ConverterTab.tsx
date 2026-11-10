import { useCallback, useState } from 'react';
import { Loader2, Download, AlertCircle, CheckCircle2, FolderCheck } from 'lucide-react';
import { DropZone, FileEntry } from '../DropZone';
import { DirectSaveControl } from '../DirectSaveControl';
import { Language, translations } from '../../i18n/translations';

interface ConverterTabProps {
  language: Language;
}

const SUPPORTED_FORMATS = ['WebP', 'JPG', 'PNG', 'HEIC', 'BMP', 'GIF', 'TIFF', 'ICO', 'PDF'];

export function ConverterTab({ language }: ConverterTabProps) {
  const [files, setFiles] = useState<FileEntry[]>([]);
  const [targetFormat, setTargetFormat] = useState('WebP');
  const [isProcessing, setIsProcessing] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [result, setResult] = useState<{ url: string; name: string } | null>(null);
  const [directSaveResult, setDirectSaveResult] = useState<{ count: number; dir: string } | null>(null);
  const [directSaveConfig, setDirectSaveConfig] = useState({ enabled: false, destinationDir: '' });

  const handleConfigChange = useCallback((cfg: { enabled: boolean; destinationDir: string }) => {
    setDirectSaveConfig(cfg);
  }, []);

  const t = translations[language];

  const handleConvert = async () => {
    if (files.length === 0) return;
    setIsProcessing(true);
    setError(null);
    setResult(null);
    setDirectSaveResult(null);

    try {
      const formData = new FormData();
      formData.append('targetFormat', targetFormat);

      if (directSaveConfig.enabled && directSaveConfig.destinationDir.trim()) {
        formData.append('destinationDir', directSaveConfig.destinationDir.trim());
      }

      let endpoint = '/api/convert/batch';
      if (files.length === 1) {
        endpoint = '/api/convert';
        formData.append('file', files[0].file);
      } else {
        files.forEach((f) => formData.append('files', f.file));
      }

      const res = await fetch(endpoint, { method: 'POST', body: formData });
      if (!res.ok) {
        const errJson = await res.json().catch(() => ({}));
        throw new Error(errJson.error || 'Conversion failed.');
      }

      const contentType = res.headers.get('content-type') || '';
      if (contentType.includes('application/json')) {
        const json = await res.json();
        if (json.savedDirectly) {
          setDirectSaveResult({ count: json.fileCount, dir: json.destinationDir });
          return;
        }
      }

      const blob = await res.blob();
      const url = URL.createObjectURL(blob);
      let downloadName = 'converted_images.zip';
      if (files.length === 1) {
        const orig = files[0].file.name;
        downloadName = `${orig.replace(/\.[^/.]+$/, '')}.${targetFormat.toLowerCase()}`;
      }

      setResult({ url, name: downloadName });
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : 'Unknown error');
    } finally {
      setIsProcessing(false);
    }
  };

  return (
    <div className="card">
      <div style={{ marginBottom: '1.25rem' }}>
        <h2 style={{ fontSize: '1.3rem', fontWeight: 700, color: 'var(--accent)' }}>{t.convert.title}</h2>
        <p style={{ fontSize: '0.85rem', color: 'var(--text-muted)' }}>{t.convert.subtitle}</p>
      </div>

      <DropZone
        language={language}
        files={files}
        onFilesChange={setFiles}
        accept=".jpg,.jpeg,.png,.webp,.heic,.bmp,.tiff,.tif,.gif,.ico,.tga"
        multiple={true}
      />

      <div className="settings-grid">
        <div className="form-group">
          <label>{t.convert.formatLabel}</label>
          <select
            className="form-control"
            value={targetFormat}
            onChange={(e) => setTargetFormat(e.target.value)}
          >
            {SUPPORTED_FORMATS.map((fmt) => (
              <option key={fmt} value={fmt}>
                {fmt}
              </option>
            ))}
          </select>
        </div>
      </div>

      <DirectSaveControl language={language} onConfigChange={handleConfigChange} />

      <button className="btn-primary" onClick={handleConvert} disabled={files.length === 0 || isProcessing}>
        {isProcessing ? (
          <>
            <Loader2 className="animate-spin" size={20} /> {t.common.processing}
          </>
        ) : (
          t.convert.submitBtn
        )}
      </button>

      {error && (
        <div
          style={{
            marginTop: '1rem',
            padding: '0.75rem',
            background: 'rgba(239, 68, 68, 0.15)',
            border: '1px solid var(--danger)',
            borderRadius: '0.5rem',
            display: 'flex',
            alignItems: 'center',
            gap: '0.5rem',
            color: '#fca5a5',
          }}
        >
          <AlertCircle size={18} />
          <span>
            {t.common.error} {error}
          </span>
        </div>
      )}

      {directSaveResult && (
        <div className="result-banner">
          <div style={{ display: 'flex', alignItems: 'center', gap: '0.5rem', color: 'var(--success)' }}>
            <FolderCheck size={20} />
            <span style={{ fontWeight: 600 }}>
              {t.common.savedDirectlyMsg
                .replace('{count}', directSaveResult.count.toString())
                .replace('{path}', directSaveResult.dir)}
            </span>
          </div>
        </div>
      )}

      {result && (
        <div className="result-banner">
          <div style={{ display: 'flex', alignItems: 'center', gap: '0.5rem', color: 'var(--success)' }}>
            <CheckCircle2 size={20} />
            <span style={{ fontWeight: 600 }}>{t.common.success}</span>
          </div>

          <a
            href={result.url}
            download={result.name}
            style={{
              background: 'var(--accent)',
              color: '#0f172a',
              padding: '0.5rem 1rem',
              borderRadius: '0.4rem',
              fontWeight: 700,
              textDecoration: 'none',
              display: 'flex',
              alignItems: 'center',
              gap: '0.4rem',
              fontSize: '0.9rem',
            }}
          >
            <Download size={16} /> {t.common.download}
          </a>
        </div>
      )}
    </div>
  );
}

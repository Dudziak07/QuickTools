import { useCallback, useState } from 'react';
import { Loader2, Download, AlertCircle, CheckCircle2, FolderCheck } from 'lucide-react';
import { DropZone, FileEntry } from '../DropZone';
import { DirectSaveControl } from '../DirectSaveControl';
import { Language, translations } from '../../i18n/translations';

interface CompressorTabProps {
  language: Language;
}

export function CompressorTab({ language }: CompressorTabProps) {
  const [files, setFiles] = useState<FileEntry[]>([]);
  const [ratio, setRatio] = useState(50);
  const [stripMetadata, setStripMetadata] = useState(true);
  const [isProcessing, setIsProcessing] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [result, setResult] = useState<{ url: string; name: string } | null>(null);
  const [directSaveResult, setDirectSaveResult] = useState<{ count: number; dir: string } | null>(null);
  const [directSaveConfig, setDirectSaveConfig] = useState({ enabled: false, destinationDir: '' });

  const handleConfigChange = useCallback((cfg: { enabled: boolean; destinationDir: string }) => {
    setDirectSaveConfig(cfg);
  }, []);

  const t = translations[language];

  const handleCompress = async () => {
    if (files.length === 0) return;
    setIsProcessing(true);
    setError(null);
    setResult(null);
    setDirectSaveResult(null);

    try {
      const formData = new FormData();
      formData.append('ratio', ratio.toString());
      formData.append('stripMetadata', stripMetadata.toString());

      if (directSaveConfig.enabled && directSaveConfig.destinationDir.trim()) {
        formData.append('destinationDir', directSaveConfig.destinationDir.trim());
      }

      let endpoint = '/api/compress/batch';
      if (files.length === 1) {
        endpoint = '/api/compress';
        formData.append('file', files[0].file);
      } else {
        files.forEach((f) => formData.append('files', f.file));
      }

      const res = await fetch(endpoint, { method: 'POST', body: formData });
      if (!res.ok) {
        const errJson = await res.json().catch(() => ({}));
        throw new Error(errJson.error || 'Compression failed.');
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
      let downloadName = 'compressed_files.zip';
      if (files.length === 1) {
        const orig = files[0].file.name;
        const ext = orig.substring(orig.lastIndexOf('.'));
        downloadName = `${orig.replace(/\.[^/.]+$/, '')}_compressed${ext}`;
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
        <h2 style={{ fontSize: '1.3rem', fontWeight: 700, color: 'var(--accent)' }}>{t.compress.title}</h2>
        <p style={{ fontSize: '0.85rem', color: 'var(--text-muted)' }}>{t.compress.subtitle}</p>
      </div>

      <DropZone
        language={language}
        files={files}
        onFilesChange={setFiles}
        accept=".pdf,.jpg,.jpeg,.png,.webp,.bmp,.tiff,.tif,.gif,.ico,.tga,.heic,.docx,.xlsx,.pptx,.svg,.html,.css,.js,.json,.xml"
        multiple={true}
      />

      <div className="settings-grid">
        <div className="form-group">
          <label>{t.compress.ratioLabel.replace('{ratio}', ratio.toString())}</label>
          <input
            type="range"
            min="1"
            max="100"
            value={ratio}
            onChange={(e) => setRatio(Number(e.target.value))}
            style={{ width: '100%', accentColor: 'var(--accent)' }}
          />
        </div>

        <div className="form-group" style={{ justifyContent: 'center' }}>
          <label
            style={{
              display: 'flex',
              alignItems: 'center',
              gap: '0.5rem',
              cursor: 'pointer',
              textTransform: 'none',
              fontSize: '0.9rem',
              color: 'var(--text-main)',
            }}
          >
            <input
              type="checkbox"
              checked={stripMetadata}
              onChange={(e) => setStripMetadata(e.target.checked)}
              style={{ width: '1.1rem', height: '1.1rem', accentColor: 'var(--accent)' }}
            />
            {t.compress.stripMetadata}
          </label>
        </div>
      </div>

      <DirectSaveControl language={language} onConfigChange={handleConfigChange} />

      <button className="btn-primary" onClick={handleCompress} disabled={files.length === 0 || isProcessing}>
        {isProcessing ? (
          <>
            <Loader2 className="animate-spin" size={20} /> {t.common.processing}
          </>
        ) : (
          t.compress.submitBtn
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

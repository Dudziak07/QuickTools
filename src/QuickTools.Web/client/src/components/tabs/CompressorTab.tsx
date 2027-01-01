import { useCallback, useState } from 'react';
import { Loader2, Download, AlertCircle, CheckCircle2, FolderCheck } from 'lucide-react';
import { DropZone, FileEntry } from '../DropZone';
import { DirectSaveControl } from '../DirectSaveControl';
import { Language, translations } from '../../i18n/translations';
import { useDownloadResult } from '../../hooks/useDownloadResult';

interface CompressorTabProps {
  language: Language;
}

export function CompressorTab({ language }: CompressorTabProps) {
  const [files, setFiles] = useState<FileEntry[]>([]);
  const [ratio, setRatio] = useState(50);
  const [stripMetadata, setStripMetadata] = useState(true);
  const [isProcessing, setIsProcessing] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [result, setResult] = useDownloadResult();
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
        const dotIdx = orig.lastIndexOf('.');
        const ext = dotIdx > 0 ? orig.substring(dotIdx) : '';
        const base = dotIdx > 0 ? orig.slice(0, dotIdx) : orig;
        downloadName = `${base}_compressed${ext}`;
      }

      setResult({ url, name: downloadName });
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : 'Unknown error');
    } finally {
      setIsProcessing(false);
    }
  };

  return (
    <section>
      <div className="view-header">
        <h1 className="view-title">{t.compress.title}</h1>
        <p className="view-subtitle">{t.compress.subtitle}</p>
      </div>

      <div className="workspace-grid">
        <div className="panel">
          <DropZone
            language={language}
            files={files}
            onFilesChange={setFiles}
            accept=".pdf,.jpg,.jpeg,.png,.webp,.bmp,.tiff,.tif,.gif,.ico,.tga,.heic,.docx,.xlsx,.pptx,.svg,.html,.css,.js,.json,.xml"
            multiple={true}
          />
        </div>

        <div className="panel panel-stack">
          <div className="form-group">
            <label>{t.compress.presetsLabel}</label>
            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(3, 1fr)', gap: '0.45rem' }}>
              <button
                type="button"
                className="btn-secondary"
                onClick={() => { setRatio(10); setStripMetadata(false); }}
              >
                {t.compress.presetArchive}
              </button>
              <button
                type="button"
                className="btn-secondary"
                onClick={() => { setRatio(65); setStripMetadata(true); }}
              >
                {t.compress.presetBalanced}
              </button>
              <button
                type="button"
                className="btn-secondary"
                onClick={() => { setRatio(85); setStripMetadata(true); }}
              >
                {t.compress.presetMax}
              </button>
            </div>
          </div>

          <div className="form-group">
            <label className="tabular-nums">
              {t.compress.ratioLabel.replace('{ratio}', ratio.toString())}
            </label>
            <input
              type="range"
              className="range-input"
              min="1"
              max="100"
              value={ratio}
              onChange={(e) => setRatio(Number(e.target.value))}
            />
          </div>

          <label className="checkbox-label">
            <input
              type="checkbox"
              className="checkbox-input"
              checked={stripMetadata}
              onChange={(e) => setStripMetadata(e.target.checked)}
            />
            <span>{t.compress.stripMetadata}</span>
          </label>

          <DirectSaveControl language={language} onConfigChange={handleConfigChange} />

          <button
            type="button"
            className="btn-primary"
            onClick={handleCompress}
            disabled={files.length === 0 || isProcessing}
          >
            {isProcessing ? (
              <>
                <Loader2 className="animate-spin" size={18} /> {t.common.processing}
              </>
            ) : (
              t.compress.submitBtn
            )}
          </button>

          {error && (
            <div className="error-banner">
              <AlertCircle size={18} />
              <span>
                {t.common.error} {error}
              </span>
            </div>
          )}

          {directSaveResult && (
            <div className="result-banner">
              <div className="result-status">
                <FolderCheck size={18} />
                <span>
                  {t.common.savedDirectlyMsg
                    .replace('{count}', directSaveResult.count.toString())
                    .replace('{path}', directSaveResult.dir)}
                </span>
              </div>
            </div>
          )}

          {result && (
            <div className="result-banner">
              <div className="result-status">
                <CheckCircle2 size={18} />
                <span>{t.common.success}</span>
              </div>

              <a href={result.url} download={result.name} className="download-btn">
                <Download size={15} /> {t.common.download}
              </a>
            </div>
          )}
        </div>
      </div>
    </section>
  );
}

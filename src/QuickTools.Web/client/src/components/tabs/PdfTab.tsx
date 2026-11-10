import { useCallback, useState } from 'react';
import { Loader2, Download, AlertCircle, CheckCircle2, Copy, Sparkles, FolderCheck } from 'lucide-react';
import { DropZone, FileEntry } from '../DropZone';
import { DirectSaveControl } from '../DirectSaveControl';
import { Language, translations } from '../../i18n/translations';

type PdfAction = 'merge' | 'split' | 'extract' | 'insert' | 'encrypt' | 'decrypt' | 'toImages' | 'imagesToPdf' | 'rotate';

interface PdfTabProps {
  language: Language;
}

export function PdfTab({ language }: PdfTabProps) {
  const [action, setAction] = useState<PdfAction>('merge');
  const [files, setFiles] = useState<FileEntry[]>([]);
  const [isProcessing, setIsProcessing] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [result, setResult] = useState<{ url: string; name: string } | null>(null);
  const [directSaveResult, setDirectSaveResult] = useState<{ count: number; dir: string } | null>(null);
  const [directSaveConfig, setDirectSaveConfig] = useState({ enabled: false, destinationDir: '' });

  const handleConfigChange = useCallback((cfg: { enabled: boolean; destinationDir: string }) => {
    setDirectSaveConfig(cfg);
  }, []);

  // Split parameters
  const [pagesPerSplit, setPagesPerSplit] = useState(1);

  // PDF to Images parameters
  const [toImagesFormat, setToImagesFormat] = useState('png');
  const [toImagesDpi, setToImagesDpi] = useState(150);

  // Extract / Rotate / Insert parameters
  const [pageRange, setPageRange] = useState('1-3');
  const [afterPage, setAfterPage] = useState(1);
  const [rotationAngle, setRotationAngle] = useState(90);

  // Encrypt & Password Generator parameters
  const [password, setPassword] = useState('');
  const [genLength, setGenLength] = useState(12);
  const [genUpper, setGenUpper] = useState(true);
  const [genLower, setGenLower] = useState(true);
  const [genNumbers, setGenNumbers] = useState(true);
  const [genSymbols, setGenSymbols] = useState(false);
  const [generatedPw, setGeneratedPw] = useState('');
  const [copied, setCopied] = useState(false);

  const t = translations[language];

  const handleActionChange = (newAction: PdfAction) => {
    setAction(newAction);
    setFiles([]);
    setError(null);
    setResult(null);
    setDirectSaveResult(null);
  };

  const generatePassword = () => {
    let charSet = '';
    if (genLower) charSet += 'abcdefghijklmnopqrstuvwxyz';
    if (genUpper) charSet += 'ABCDEFGHIJKLMNOPQRSTUVWXYZ';
    if (genNumbers) charSet += '0123456789';
    if (genSymbols) charSet += '!@#$%^&*()_+-=[]{}|;:,.<>?';

    if (!charSet) return;

    let res = '';
    for (let i = 0; i < genLength; i++) {
      const idx = Math.floor(Math.random() * charSet.length);
      res += charSet[idx];
    }
    setGeneratedPw(res);
    setCopied(false);
  };

  const copyToClipboard = () => {
    if (!generatedPw) return;
    navigator.clipboard.writeText(generatedPw);
    setCopied(true);
    setTimeout(() => setCopied(false), 2000);
  };

  const handleExecute = async () => {
    if (files.length === 0) return;
    setIsProcessing(true);
    setError(null);
    setResult(null);
    setDirectSaveResult(null);

    try {
      const formData = new FormData();
      let endpoint = '';
      let defaultName = 'output.pdf';

      if (directSaveConfig.enabled && directSaveConfig.destinationDir.trim()) {
        formData.append('destinationDir', directSaveConfig.destinationDir.trim());
      }

      if (action === 'merge') {
        if (files.length < 2) {
          throw new Error(t.pdf.merge.prompt);
        }
        endpoint = '/api/pdf/merge';
        files.forEach((f) => formData.append('files', f.file));
        defaultName = 'merged_document.pdf';
      } else if (action === 'split') {
        endpoint = '/api/pdf/split';
        formData.append('file', files[0].file);
        formData.append('pagesPerSplit', pagesPerSplit.toString());
        defaultName = `${files[0].file.name.replace(/\.[^/.]+$/, '')}_split.zip`;
      } else if (action === 'extract') {
        endpoint = '/api/pdf/extract';
        formData.append('file', files[0].file);
        formData.append('pageRange', pageRange);
        defaultName = `${files[0].file.name.replace(/\.[^/.]+$/, '')}_extracted.pdf`;
      } else if (action === 'insert') {
        endpoint = '/api/pdf/insert';
        formData.append('file', files[0].file);
        formData.append('afterPage', afterPage.toString());
        defaultName = `${files[0].file.name.replace(/\.[^/.]+$/, '')}_modified.pdf`;
      } else if (action === 'rotate') {
        endpoint = '/api/pdf/rotate';
        formData.append('file', files[0].file);
        formData.append('angle', rotationAngle.toString());
        if (pageRange.trim()) formData.append('pageRange', pageRange);
        defaultName = `${files[0].file.name.replace(/\.[^/.]+$/, '')}_rotated.pdf`;
      } else if (action === 'encrypt') {
        if (!password.trim()) {
          throw new Error(t.pdf.encrypt.passwordPlaceholder);
        }
        endpoint = '/api/pdf/encrypt';
        files.forEach((f) => formData.append('files', f.file));
        formData.append('password', password);
        defaultName = files.length > 1 ? 'encrypted_pdfs.zip' : `${files[0].file.name.replace(/\.[^/.]+$/, '')}_encrypted.pdf`;
      } else if (action === 'decrypt') {
        if (!password.trim()) {
          throw new Error(t.pdf.decrypt.passwordPlaceholder);
        }
        endpoint = '/api/pdf/decrypt';
        files.forEach((f) => formData.append('files', f.file));
        formData.append('password', password);
        defaultName = files.length > 1 ? 'decrypted_pdfs.zip' : `${files[0].file.name.replace(/\.[^/.]+$/, '')}_decrypted.pdf`;
      } else if (action === 'toImages') {
        endpoint = '/api/pdf/to-images';
        formData.append('file', files[0].file);
        formData.append('targetFormat', toImagesFormat);
        formData.append('dpi', toImagesDpi.toString());
        defaultName = `${files[0].file.name.replace(/\.[^/.]+$/, '')}_images.zip`;
      } else if (action === 'imagesToPdf') {
        endpoint = '/api/pdf/images-to-pdf';
        files.forEach((f) => formData.append('files', f.file));
        defaultName = 'images_converted.pdf';
      }

      const res = await fetch(endpoint, { method: 'POST', body: formData });
      if (!res.ok) {
        const errJson = await res.json().catch(() => ({}));
        throw new Error(errJson.error || 'Operation failed.');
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
      setResult({ url, name: defaultName });
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : 'Unknown error');
    } finally {
      setIsProcessing(false);
    }
  };

  return (
    <div className="card">
      <div style={{ marginBottom: '1.25rem' }}>
        <h2 style={{ fontSize: '1.3rem', fontWeight: 700, color: 'var(--accent)' }}>{t.pdf.title}</h2>
        <p style={{ fontSize: '0.85rem', color: 'var(--text-muted)' }}>{t.pdf.subtitle}</p>
      </div>

      {/* Sub-action tabs */}
      <div style={{ display: 'flex', gap: '0.4rem', flexWrap: 'wrap', marginBottom: '1.5rem' }}>
        {(
          [
            ['merge', t.pdf.actions.merge],
            ['split', t.pdf.actions.split],
            ['extract', t.pdf.actions.extract],
            ['insert', t.pdf.actions.insert],
            ['encrypt', t.pdf.actions.encrypt],
            ['decrypt', t.pdf.actions.decrypt],
            ['toImages', t.pdf.actions.toImages],
            ['imagesToPdf', t.pdf.actions.imagesToPdf],
            ['rotate', t.pdf.actions.rotate],
          ] as const
        ).map(([key, label]) => (
          <button
            key={key}
            className={`tab-btn ${action === key ? 'active' : ''}`}
            onClick={() => handleActionChange(key)}
            style={{ fontSize: '0.85rem', padding: '0.4rem 0.9rem' }}
          >
            {label}
          </button>
        ))}
      </div>

      {/* DropZone configured per action */}
      {action === 'imagesToPdf' ? (
        <DropZone
          language={language}
          files={files}
          onFilesChange={setFiles}
          accept=".jpg,.jpeg,.png,.webp,.heic,.bmp,.tiff,.tif,.gif,.ico,.tga"
          multiple={true}
          allowReorder={true}
        />
      ) : action === 'merge' ? (
        <DropZone
          language={language}
          files={files}
          onFilesChange={setFiles}
          accept=".pdf"
          multiple={true}
          allowReorder={true}
        />
      ) : action === 'encrypt' || action === 'decrypt' ? (
        <DropZone
          language={language}
          files={files}
          onFilesChange={setFiles}
          accept=".pdf"
          multiple={true}
        />
      ) : (
        <DropZone
          language={language}
          files={files}
          onFilesChange={setFiles}
          accept=".pdf"
          multiple={false}
        />
      )}

      {/* Action Specific Settings */}
      {action === 'split' && (
        <div className="settings-grid">
          <div className="form-group">
            <label>{t.pdf.split.pagesPerSplitLabel}</label>
            <input
              type="number"
              min="1"
              className="form-control"
              value={pagesPerSplit}
              onChange={(e) => setPagesPerSplit(Math.max(1, Number(e.target.value)))}
            />
          </div>
        </div>
      )}

      {action === 'extract' && (
        <div className="settings-grid">
          <div className="form-group">
            <label>{t.pdf.extract.rangeLabel}</label>
            <input
              type="text"
              className="form-control"
              value={pageRange}
              onChange={(e) => setPageRange(e.target.value)}
              placeholder={t.pdf.extract.rangePlaceholder}
            />
          </div>
        </div>
      )}

      {action === 'insert' && (
        <div className="settings-grid">
          <div className="form-group">
            <label>{t.pdf.insert.afterPageLabel}</label>
            <input
              type="number"
              min="0"
              className="form-control"
              value={afterPage}
              onChange={(e) => setAfterPage(Number(e.target.value))}
            />
          </div>
        </div>
      )}

      {action === 'rotate' && (
        <div className="settings-grid">
          <div className="form-group">
            <label>{t.pdf.rotate.angleLabel}</label>
            <select
              className="form-control"
              value={rotationAngle}
              onChange={(e) => setRotationAngle(Number(e.target.value))}
            >
              <option value={90}>{t.pdf.rotate.angle90}</option>
              <option value={180}>{t.pdf.rotate.angle180}</option>
              <option value={270}>{t.pdf.rotate.angle270}</option>
            </select>
          </div>

          <div className="form-group">
            <label>{t.pdf.rotate.rangeLabel}</label>
            <input
              type="text"
              className="form-control"
              value={pageRange}
              onChange={(e) => setPageRange(e.target.value)}
              placeholder={t.pdf.rotate.rangePlaceholder}
            />
          </div>
        </div>
      )}

      {action === 'decrypt' && (
        <div className="settings-grid">
          <div className="form-group">
            <label>{t.pdf.decrypt.passwordLabel}</label>
            <input
              type="password"
              className="form-control"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              placeholder={t.pdf.decrypt.passwordPlaceholder}
            />
          </div>
        </div>
      )}

      {action === 'toImages' && (
        <div className="settings-grid">
          <div className="form-group">
            <label>{t.pdf.toImages.formatLabel}</label>
            <select
              className="form-control"
              value={toImagesFormat}
              onChange={(e) => setToImagesFormat(e.target.value)}
            >
              <option value="png">PNG</option>
              <option value="jpg">JPG (JPEG)</option>
              <option value="webp">WebP</option>
            </select>
          </div>

          <div className="form-group">
            <label>{t.pdf.toImages.dpiLabel.replace('{dpi}', toImagesDpi.toString())}</label>
            <input
              type="range"
              min="72"
              max="600"
              step="10"
              value={toImagesDpi}
              onChange={(e) => setToImagesDpi(Number(e.target.value))}
              style={{ width: '100%', accentColor: 'var(--accent)' }}
            />
          </div>
        </div>
      )}

      {action === 'encrypt' && (
        <div style={{ marginBottom: '1.5rem' }}>
          <div className="form-group" style={{ marginBottom: '1rem' }}>
            <label>{t.pdf.encrypt.passwordLabel}</label>
            <input
              type="text"
              className="form-control"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              placeholder={t.pdf.encrypt.passwordPlaceholder}
            />
          </div>

          {/* Strong Password Generator Card */}
          <div
            style={{
              background: 'rgba(15, 23, 42, 0.4)',
              border: '1px solid var(--border)',
              borderRadius: '0.75rem',
              padding: '1rem',
            }}
          >
            <h4
              style={{
                fontSize: '0.85rem',
                color: 'var(--accent)',
                marginBottom: '0.75rem',
                textTransform: 'uppercase',
                fontWeight: 700,
              }}
            >
              {t.pdf.encrypt.generatorTitle}
            </h4>

            <div style={{ marginBottom: '0.75rem' }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: '0.85rem', marginBottom: '0.3rem' }}>
                <span>{t.pdf.encrypt.lengthLabel.replace('{len}', genLength.toString())}</span>
              </div>
              <input
                type="range"
                min="6"
                max="32"
                value={genLength}
                onChange={(e) => setGenLength(Number(e.target.value))}
                style={{ width: '100%', accentColor: 'var(--accent)' }}
              />
            </div>

            <div
              style={{
                display: 'grid',
                gridTemplateColumns: 'repeat(auto-fit, minmax(130px, 1fr))',
                gap: '0.5rem',
                marginBottom: '0.75rem',
              }}
            >
              <label style={{ fontSize: '0.8rem', display: 'flex', alignItems: 'center', gap: '0.3rem', cursor: 'pointer' }}>
                <input
                  type="checkbox"
                  checked={genUpper}
                  onChange={(e) => setGenUpper(e.target.checked)}
                  style={{ accentColor: 'var(--accent)' }}
                />
                {t.pdf.encrypt.upper}
              </label>
              <label style={{ fontSize: '0.8rem', display: 'flex', alignItems: 'center', gap: '0.3rem', cursor: 'pointer' }}>
                <input
                  type="checkbox"
                  checked={genLower}
                  onChange={(e) => setGenLower(e.target.checked)}
                  style={{ accentColor: 'var(--accent)' }}
                />
                {t.pdf.encrypt.lower}
              </label>
              <label style={{ fontSize: '0.8rem', display: 'flex', alignItems: 'center', gap: '0.3rem', cursor: 'pointer' }}>
                <input
                  type="checkbox"
                  checked={genNumbers}
                  onChange={(e) => setGenNumbers(e.target.checked)}
                  style={{ accentColor: 'var(--accent)' }}
                />
                {t.pdf.encrypt.numbers}
              </label>
              <label style={{ fontSize: '0.8rem', display: 'flex', alignItems: 'center', gap: '0.3rem', cursor: 'pointer' }}>
                <input
                  type="checkbox"
                  checked={genSymbols}
                  onChange={(e) => setGenSymbols(e.target.checked)}
                  style={{ accentColor: 'var(--accent)' }}
                />
                {t.pdf.encrypt.symbols}
              </label>
            </div>

            {generatedPw && (
              <div
                style={{
                  display: 'flex',
                  alignItems: 'center',
                  gap: '0.5rem',
                  background: 'var(--bg-primary)',
                  padding: '0.4rem 0.6rem',
                  borderRadius: '0.4rem',
                  marginBottom: '0.75rem',
                  fontFamily: 'monospace',
                  fontSize: '0.9rem',
                }}
              >
                <span style={{ flex: 1, wordBreak: 'break-all', color: 'var(--accent)' }}>{generatedPw}</span>
                <button
                  onClick={copyToClipboard}
                  style={{
                    background: 'none',
                    border: 'none',
                    color: copied ? 'var(--success)' : 'var(--text-muted)',
                    cursor: 'pointer',
                    display: 'flex',
                    alignItems: 'center',
                    gap: '0.2rem',
                    fontSize: '0.75rem',
                  }}
                >
                  <Copy size={14} /> {copied ? t.pdf.encrypt.copied : t.pdf.encrypt.copyBtn}
                </button>
                <button
                  onClick={() => setPassword(generatedPw)}
                  style={{
                    background: 'var(--accent)',
                    color: '#0f172a',
                    border: 'none',
                    padding: '0.2rem 0.5rem',
                    borderRadius: '0.25rem',
                    fontSize: '0.75rem',
                    fontWeight: 700,
                    cursor: 'pointer',
                  }}
                >
                  {t.pdf.encrypt.applyBtn}
                </button>
              </div>
            )}

            <button
              onClick={generatePassword}
              style={{
                background: 'var(--bg-secondary)',
                border: '1px solid var(--border)',
                color: 'var(--text-main)',
                padding: '0.4rem 0.75rem',
                borderRadius: '0.4rem',
                fontSize: '0.8rem',
                fontWeight: 600,
                cursor: 'pointer',
                display: 'flex',
                alignItems: 'center',
                gap: '0.3rem',
              }}
            >
              <Sparkles size={14} color="var(--accent)" /> {t.pdf.encrypt.generateBtn}
            </button>
          </div>
        </div>
      )}

      <DirectSaveControl language={language} onConfigChange={handleConfigChange} />

      {/* Action Execution Button */}
      <button className="btn-primary" onClick={handleExecute} disabled={files.length === 0 || isProcessing}>
        {isProcessing ? (
          <>
            <Loader2 className="animate-spin" size={20} /> {t.common.processing}
          </>
        ) : action === 'merge' ? (
          t.pdf.merge.submitBtn
        ) : action === 'split' ? (
          t.pdf.split.submitBtn
        ) : action === 'extract' ? (
          t.pdf.extract.submitBtn
        ) : action === 'insert' ? (
          t.pdf.insert.submitBtn
        ) : action === 'encrypt' ? (
          t.pdf.encrypt.submitBtn
        ) : action === 'decrypt' ? (
          t.pdf.decrypt.submitBtn
        ) : action === 'toImages' ? (
          t.pdf.toImages.submitBtn
        ) : action === 'imagesToPdf' ? (
          t.pdf.imagesToPdf.submitBtn
        ) : (
          t.pdf.rotate.submitBtn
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

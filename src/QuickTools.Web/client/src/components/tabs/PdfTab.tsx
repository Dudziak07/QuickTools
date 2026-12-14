import { useCallback, useState } from 'react';
import { Loader2, Download, AlertCircle, CheckCircle2, Copy, Sparkles, FolderCheck } from 'lucide-react';
import { DropZone, FileEntry } from '../DropZone';
import { DirectSaveControl } from '../DirectSaveControl';
import { Language, translations } from '../../i18n/translations';
import { useDownloadResult } from '../../hooks/useDownloadResult';

export type PdfAction =
  | 'merge'
  | 'split'
  | 'extract'
  | 'insert'
  | 'encrypt'
  | 'decrypt'
  | 'toImages'
  | 'imagesToPdf'
  | 'rotate';

interface PdfTabProps {
  language: Language;
  activeAction?: PdfAction;
  onActionChange?: (action: PdfAction) => void;
}

export function PdfTab({ language, activeAction, onActionChange }: PdfTabProps) {
  const [internalAction, setInternalAction] = useState<PdfAction>('merge');
  const action = activeAction ?? internalAction;

  const [files, setFiles] = useState<FileEntry[]>([]);
  const [isProcessing, setIsProcessing] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [result, setResult] = useDownloadResult();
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
    setInternalAction(newAction);
    onActionChange?.(newAction);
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
        endpoint = '/api/pdf/merge';
        files.forEach((f) => formData.append('files', f.file));
        defaultName = 'merged_document.pdf';
      } else if (action === 'split') {
        endpoint = '/api/pdf/split';
        formData.append('file', files[0].file);
        formData.append('pagesPerSplit', pagesPerSplit.toString());
        defaultName = `${files[0].file.name.replace(/\.pdf$/i, '')}_split.zip`;
      } else if (action === 'extract') {
        endpoint = '/api/pdf/extract';
        formData.append('file', files[0].file);
        formData.append('pageRange', pageRange);
        defaultName = `${files[0].file.name.replace(/\.pdf$/i, '')}_extracted.pdf`;
      } else if (action === 'insert') {
        endpoint = '/api/pdf/insert';
        formData.append('file', files[0].file);
        formData.append('afterPage', afterPage.toString());
        defaultName = `${files[0].file.name.replace(/\.pdf$/i, '')}_modified.pdf`;
      } else if (action === 'encrypt') {
        endpoint = '/api/pdf/encrypt';
        files.forEach((f) => formData.append('files', f.file));
        formData.append('password', password);
        defaultName = files.length === 1
          ? `${files[0].file.name.replace(/\.pdf$/i, '')}_encrypted.pdf`
          : 'encrypted_pdfs.zip';
      } else if (action === 'decrypt') {
        endpoint = '/api/pdf/decrypt';
        files.forEach((f) => formData.append('files', f.file));
        formData.append('password', password);
        defaultName = files.length === 1
          ? `${files[0].file.name.replace(/\.pdf$/i, '')}_decrypted.pdf`
          : 'decrypted_pdfs.zip';
      } else if (action === 'toImages') {
        endpoint = '/api/pdf/to-images';
        formData.append('file', files[0].file);
        formData.append('targetFormat', toImagesFormat);
        formData.append('dpi', toImagesDpi.toString());
        defaultName = `${files[0].file.name.replace(/\.pdf$/i, '')}_images.zip`;
      } else if (action === 'imagesToPdf') {
        endpoint = '/api/pdf/images-to-pdf';
        files.forEach((f) => formData.append('files', f.file));
        defaultName = 'images_converted.pdf';
      } else if (action === 'rotate') {
        endpoint = '/api/pdf/rotate';
        formData.append('file', files[0].file);
        formData.append('angle', rotationAngle.toString());
        formData.append('pageRange', pageRange || 'all');
        defaultName = `${files[0].file.name.replace(/\.pdf$/i, '')}_rotated.pdf`;
      }

      const res = await fetch(endpoint, { method: 'POST', body: formData });
      if (!res.ok) {
        const errJson = await res.json().catch(() => ({}));
        throw new Error(errJson.error || 'PDF operation failed.');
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

  const actionPrompt =
    action === 'merge'
      ? t.pdf.merge.prompt
      : action === 'split'
      ? t.pdf.split.prompt
      : action === 'extract'
      ? t.pdf.extract.prompt
      : action === 'insert'
      ? t.pdf.insert.prompt
      : action === 'encrypt'
      ? t.pdf.encrypt.prompt
      : action === 'decrypt'
      ? t.pdf.decrypt.prompt
      : action === 'toImages'
      ? t.pdf.toImages.prompt
      : action === 'imagesToPdf'
      ? t.pdf.imagesToPdf.prompt
      : t.pdf.rotate.prompt;

  return (
    <section>
      <div className="view-header">
        <h1 className="view-title">{t.pdf.title}</h1>
        <p className="view-subtitle">{t.pdf.subtitle}</p>
      </div>

      {/* PDF Sub-navigation */}
      <div className="pdf-subnav" role="tablist" aria-label={t.pdf.title}>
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
            type="button"
            className={`pdf-subnav-btn ${action === key ? 'active' : ''}`}
            onClick={() => handleActionChange(key)}
          >
            {label}
          </button>
        ))}
      </div>

      <div className="workspace-grid">
        {/* Left panel: DropZone */}
        <div className="panel">
          <p className="action-hint">{actionPrompt}</p>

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
        </div>

        {/* Right panel: Action Settings & Execution */}
        <div className="panel panel-stack">
          {action === 'split' && (
            <div className="form-group">
              <label>{t.pdf.split.pagesPerSplitLabel}</label>
              <input
                type="number"
                min="1"
                className="form-control tabular-nums"
                value={pagesPerSplit}
                onChange={(e) => setPagesPerSplit(Math.max(1, Number(e.target.value)))}
              />
            </div>
          )}

          {action === 'extract' && (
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
          )}

          {action === 'insert' && (
            <div className="form-group">
              <label>{t.pdf.insert.afterPageLabel}</label>
              <input
                type="number"
                min="0"
                className="form-control tabular-nums"
                value={afterPage}
                onChange={(e) => setAfterPage(Number(e.target.value))}
              />
            </div>
          )}

          {action === 'rotate' && (
            <>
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
            </>
          )}

          {action === 'decrypt' && (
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
          )}

          {action === 'toImages' && (
            <>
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
                <label className="tabular-nums">
                  {t.pdf.toImages.dpiLabel.replace('{dpi}', toImagesDpi.toString())}
                </label>
                <input
                  type="range"
                  className="range-input"
                  min="72"
                  max="600"
                  step="10"
                  value={toImagesDpi}
                  onChange={(e) => setToImagesDpi(Number(e.target.value))}
                />
              </div>
            </>
          )}

          {action === 'encrypt' && (
            <>
              <div className="form-group">
                <label>{t.pdf.encrypt.passwordLabel}</label>
                <input
                  type="text"
                  className="form-control"
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                  placeholder={t.pdf.encrypt.passwordPlaceholder}
                />
              </div>

              <div className="pw-generator-card">
                <h4 className="pw-generator-title">{t.pdf.encrypt.generatorTitle}</h4>

                <div className="form-group">
                  <label className="tabular-nums">
                    {t.pdf.encrypt.lengthLabel.replace('{len}', genLength.toString())}
                  </label>
                  <input
                    type="range"
                    className="range-input"
                    min="6"
                    max="32"
                    value={genLength}
                    onChange={(e) => setGenLength(Number(e.target.value))}
                  />
                </div>

                <div className="pw-options-grid">
                  <label className="pw-option-label">
                    <input
                      type="checkbox"
                      className="checkbox-input"
                      checked={genUpper}
                      onChange={(e) => setGenUpper(e.target.checked)}
                    />
                    {t.pdf.encrypt.upper}
                  </label>
                  <label className="pw-option-label">
                    <input
                      type="checkbox"
                      className="checkbox-input"
                      checked={genLower}
                      onChange={(e) => setGenLower(e.target.checked)}
                    />
                    {t.pdf.encrypt.lower}
                  </label>
                  <label className="pw-option-label">
                    <input
                      type="checkbox"
                      className="checkbox-input"
                      checked={genNumbers}
                      onChange={(e) => setGenNumbers(e.target.checked)}
                    />
                    {t.pdf.encrypt.numbers}
                  </label>
                  <label className="pw-option-label">
                    <input
                      type="checkbox"
                      className="checkbox-input"
                      checked={genSymbols}
                      onChange={(e) => setGenSymbols(e.target.checked)}
                    />
                    {t.pdf.encrypt.symbols}
                  </label>
                </div>

                {generatedPw && (
                  <div className="pw-preview-box">
                    <span className="pw-preview-text">{generatedPw}</span>
                    <button
                      type="button"
                      className="icon-btn"
                      onClick={copyToClipboard}
                      title={copied ? t.pdf.encrypt.copied : t.pdf.encrypt.copyBtn}
                    >
                      <Copy size={14} color={copied ? 'var(--success)' : undefined} />
                    </button>
                    <button
                      type="button"
                      className="btn-inline-accent"
                      onClick={() => setPassword(generatedPw)}
                    >
                      {t.pdf.encrypt.applyBtn}
                    </button>
                  </div>
                )}

                <button
                  type="button"
                  className="btn-secondary"
                  onClick={generatePassword}
                >
                  <Sparkles size={14} color="var(--accent)" /> {t.pdf.encrypt.generateBtn}
                </button>
              </div>
            </>
          )}

          <DirectSaveControl language={language} onConfigChange={handleConfigChange} />

          <button
            type="button"
            className="btn-primary"
            onClick={handleExecute}
            disabled={files.length === 0 || isProcessing}
          >
            {isProcessing ? (
              <>
                <Loader2 className="animate-spin" size={18} /> {t.common.processing}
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

import { useState, useRef } from 'react';
import {
  FileArchive,
  Image as ImageIcon,
  FileText,
  Upload,
  CheckCircle2,
  AlertCircle,
  Download,
  Loader2,
  Trash2,
} from 'lucide-react';

type Tab = 'compress' | 'convert' | 'pdf';

interface FileEntry {
  file: File;
  id: string;
}

export default function App() {
  const [activeTab, setActiveTab] = useState<Tab>('compress');
  const [files, setFiles] = useState<FileEntry[]>([]);
  const [isProcessing, setIsProcessing] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [resultBlob, setResultBlob] = useState<{ url: string; name: string } | null>(null);

  // Settings
  const [compressionRatio, setCompressionRatio] = useState(1);
  const [stripMetadata, setStripMetadata] = useState(true);
  const [targetFormat, setTargetFormat] = useState('WebP');
  const [pdfAction, setPdfAction] = useState<'merge' | 'extract' | 'rotate'>('merge');
  const [pageRange, setPageRange] = useState('1-3');
  const [rotationAngle, setRotationAngle] = useState(90);

  const fileInputRef = useRef<HTMLInputElement>(null);

  const handleFileSelect = (selectedFiles: FileList | null) => {
    if (!selectedFiles) return;
    setError(null);
    setResultBlob(null);

    const newEntries: FileEntry[] = Array.from(selectedFiles).map((f) => ({
      file: f,
      id: `${f.name}-${Date.now()}-${Math.random()}`,
    }));

    if (activeTab === 'pdf' && pdfAction === 'merge') {
      setFiles((prev) => [...prev, ...newEntries]);
    } else {
      setFiles(newEntries);
    }
  };

  const removeFile = (id: string) => {
    setFiles((prev) => prev.filter((f) => f.id !== id));
  };

  const formatSize = (bytes: number) => {
    if (bytes === 0) return '0 B';
    const k = 1024;
    const sizes = ['B', 'KB', 'MB', 'GB'];
    const i = Math.floor(Math.log(bytes) / Math.log(k));
    return `${(bytes / Math.pow(k, i)).toFixed(1)} ${sizes[i]}`;
  };

  const handleProcess = async () => {
    if (files.length === 0) return;
    setIsProcessing(true);
    setError(null);
    setResultBlob(null);

    try {
      const formData = new FormData();

      if (activeTab === 'compress') {
        const item = files[0];
        formData.append('file', item.file);
        formData.append('ratio', compressionRatio.toString());
        formData.append('stripMetadata', stripMetadata.toString());

        const res = await fetch('/api/compress', { method: 'POST', body: formData });
        if (!res.ok) {
          const errData = await res.json().catch(() => ({}));
          throw new Error(errData.error || 'Compression failed.');
        }

        const blob = await res.blob();
        const url = URL.createObjectURL(blob);
        const name = `${item.file.name.replace(/\.[^/.]+$/, '')}_compressed${item.file.name.substring(item.file.name.lastIndexOf('.'))}`;
        setResultBlob({ url, name });
      } else if (activeTab === 'convert') {
        const item = files[0];
        formData.append('file', item.file);
        formData.append('targetFormat', targetFormat);

        const res = await fetch('/api/convert', { method: 'POST', body: formData });
        if (!res.ok) {
          const errData = await res.json().catch(() => ({}));
          throw new Error(errData.error || 'Conversion failed.');
        }

        const blob = await res.blob();
        const url = URL.createObjectURL(blob);
        const name = `${item.file.name.replace(/\.[^/.]+$/, '')}.${targetFormat.toLowerCase()}`;
        setResultBlob({ url, name });
      } else if (activeTab === 'pdf') {
        if (pdfAction === 'merge') {
          files.forEach((f) => formData.append('files', f.file));
          const res = await fetch('/api/pdf/merge', { method: 'POST', body: formData });
          if (!res.ok) throw new Error('PDF merge failed.');
          const blob = await res.blob();
          setResultBlob({ url: URL.createObjectURL(blob), name: 'merged_document.pdf' });
        } else if (pdfAction === 'extract') {
          formData.append('file', files[0].file);
          formData.append('pageRange', pageRange);
          const res = await fetch('/api/pdf/extract', { method: 'POST', body: formData });
          if (!res.ok) throw new Error('PDF extract failed.');
          const blob = await res.blob();
          setResultBlob({ url: URL.createObjectURL(blob), name: 'extracted.pdf' });
        } else if (pdfAction === 'rotate') {
          formData.append('file', files[0].file);
          formData.append('angle', rotationAngle.toString());
          formData.append('pageRange', pageRange);
          const res = await fetch('/api/pdf/rotate', { method: 'POST', body: formData });
          if (!res.ok) throw new Error('PDF rotate failed.');
          const blob = await res.blob();
          setResultBlob({ url: URL.createObjectURL(blob), name: 'rotated.pdf' });
        }
      }
    } catch (err: any) {
      setError(err.message || 'Operation failed.');
    } finally {
      setIsProcessing(false);
    }
  };

  return (
    <div className="container">
      <header className="header">
        <h1>QuickTools</h1>
        <p>Offline High-Performance Multi-Tool Box (.NET 10 & React)</p>
      </header>

      <nav className="tabs">
        <button
          className={`tab-btn ${activeTab === 'compress' ? 'active' : ''}`}
          onClick={() => { setActiveTab('compress'); setFiles([]); setResultBlob(null); }}
        >
          <FileArchive size={18} />
          Compressor
        </button>
        <button
          className={`tab-btn ${activeTab === 'convert' ? 'active' : ''}`}
          onClick={() => { setActiveTab('convert'); setFiles([]); setResultBlob(null); }}
        >
          <ImageIcon size={18} />
          Image Converter
        </button>
        <button
          className={`tab-btn ${activeTab === 'pdf' ? 'active' : ''}`}
          onClick={() => { setActiveTab('pdf'); setFiles([]); setResultBlob(null); }}
        >
          <FileText size={18} />
          PDF Utilities
        </button>
      </nav>

      <main className="card">
        {/* Dropzone */}
        <div
          className="dropzone"
          onClick={() => fileInputRef.current?.click()}
          onDragOver={(e) => e.preventDefault()}
          onDrop={(e) => {
            e.preventDefault();
            handleFileSelect(e.dataTransfer.files);
          }}
        >
          <Upload className="dropzone-icon" size={40} />
          <p style={{ fontWeight: 600, marginBottom: '0.25rem' }}>
            Click or drag files here to upload
          </p>
          <p style={{ fontSize: '0.85rem', color: 'var(--text-muted)' }}>
            {activeTab === 'compress' && 'PDF, PNG, JPG, WebP, SVG, DOCX, XLSX, PPTX, JSON, XML, MP4'}
            {activeTab === 'convert' && 'PNG, JPG, HEIC, WebP, BMP, TIFF, GIF, ICO, TGA'}
            {activeTab === 'pdf' && 'PDF Documents'}
          </p>
          <input
            ref={fileInputRef}
            type="file"
            style={{ display: 'none' }}
            multiple={activeTab === 'pdf' && pdfAction === 'merge'}
            onChange={(e) => handleFileSelect(e.target.files)}
          />
        </div>

        {/* Selected Files List */}
        {files.length > 0 && (
          <div style={{ marginBottom: '1.5rem' }}>
            {files.map((item) => (
              <div key={item.id} className="file-item">
                <div className="file-info">
                  <FileText size={20} color="var(--accent)" />
                  <div>
                    <div className="file-name">{item.file.name}</div>
                    <div className="file-size">{formatSize(item.file.size)}</div>
                  </div>
                </div>
                <button
                  onClick={() => removeFile(item.id)}
                  style={{ background: 'none', border: 'none', color: 'var(--text-muted)', cursor: 'pointer' }}
                >
                  <Trash2 size={18} />
                </button>
              </div>
            ))}
          </div>
        )}

        {/* Tab Specific Settings */}
        <div className="settings-grid">
          {activeTab === 'compress' && (
            <>
              <div className="form-group">
                <label>Compression Level: {compressionRatio}%</label>
                <input
                  type="range"
                  min="1"
                  max="100"
                  value={compressionRatio}
                  onChange={(e) => setCompressionRatio(Number(e.target.value))}
                />
              </div>
              <div className="form-group" style={{ justifyContent: 'center' }}>
                <label style={{ display: 'flex', alignItems: 'center', gap: '0.5rem', cursor: 'pointer' }}>
                  <input
                    type="checkbox"
                    checked={stripMetadata}
                    onChange={(e) => setStripMetadata(e.target.checked)}
                  />
                  Strip Metadata (EXIF/Author)
                </label>
              </div>
            </>
          )}

          {activeTab === 'convert' && (
            <div className="form-group">
              <label>Target Format</label>
              <select
                className="form-control"
                value={targetFormat}
                onChange={(e) => setTargetFormat(e.target.value)}
              >
                <option value="WebP">WebP (Modern & Compact)</option>
                <option value="Jpg">JPG / JPEG (Universal)</option>
                <option value="Png">PNG (Lossless)</option>
                <option value="Bmp">BMP</option>
                <option value="Tiff">TIFF</option>
                <option value="Ico">ICO (Icon)</option>
              </select>
            </div>
          )}

          {activeTab === 'pdf' && (
            <>
              <div className="form-group">
                <label>Operation</label>
                <select
                  className="form-control"
                  value={pdfAction}
                  onChange={(e) => setPdfAction(e.target.value as any)}
                >
                  <option value="merge">Merge Multiple PDFs</option>
                  <option value="extract">Extract Pages</option>
                  <option value="rotate">Rotate Pages</option>
                </select>
              </div>
              {pdfAction !== 'merge' && (
                <div className="form-group">
                  <label>Page Range</label>
                  <input
                    type="text"
                    className="form-control"
                    placeholder="e.g. 1-3, 5"
                    value={pageRange}
                    onChange={(e) => setPageRange(e.target.value)}
                  />
                </div>
              )}
              {pdfAction === 'rotate' && (
                <div className="form-group">
                  <label>Rotation Angle</label>
                  <select
                    className="form-control"
                    value={rotationAngle}
                    onChange={(e) => setRotationAngle(Number(e.target.value))}
                  >
                    <option value={90}>90° Clockwise</option>
                    <option value={180}>180°</option>
                    <option value={270}>270° Clockwise</option>
                  </select>
                </div>
              )}
            </>
          )}
        </div>

        {/* Action Button */}
        <button
          className="btn-primary"
          disabled={files.length === 0 || isProcessing}
          onClick={handleProcess}
        >
          {isProcessing ? (
            <>
              <Loader2 className="animate-spin" size={20} />
              Processing...
            </>
          ) : (
            'Start Processing'
          )}
        </button>

        {/* Error message */}
        {error && (
          <div style={{ display: 'flex', alignItems: 'center', gap: '0.5rem', color: 'var(--danger)', marginTop: '1rem' }}>
            <AlertCircle size={20} />
            <span>{error}</span>
          </div>
        )}

        {/* Download result */}
        {resultBlob && (
          <div className="result-banner">
            <div style={{ display: 'flex', alignItems: 'center', gap: '0.5rem', color: 'var(--success)' }}>
              <CheckCircle2 size={24} />
              <div>
                <strong style={{ display: 'block' }}>Processing Complete!</strong>
                <span style={{ fontSize: '0.85rem', color: 'var(--text-muted)' }}>Ready for download</span>
              </div>
            </div>
            <a
              href={resultBlob.url}
              download={resultBlob.name}
              className="btn-primary"
              style={{ width: 'auto', textDecoration: 'none', padding: '0.5rem 1rem' }}
            >
              <Download size={18} />
              Download
            </a>
          </div>
        )}
      </main>
    </div>
  );
}


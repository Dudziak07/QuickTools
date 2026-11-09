import { useRef, useState } from 'react';
import { Upload, Trash2, ArrowUp, ArrowDown } from 'lucide-react';
import { Language, translations } from '../i18n/translations';

export interface FileEntry {
  file: File;
  id: string;
}

interface DropZoneProps {
  language: Language;
  files: FileEntry[];
  onFilesChange: (files: FileEntry[]) => void;
  accept?: string;
  multiple?: boolean;
  allowReorder?: boolean;
}

export function DropZone({
  language,
  files,
  onFilesChange,
  accept,
  multiple = true,
  allowReorder = false,
}: DropZoneProps) {
  const [isDragActive, setIsDragActive] = useState(false);
  const fileInputRef = useRef<HTMLInputElement>(null);
  const t = translations[language];

  const formatSize = (bytes: number) => {
    if (bytes === 0) return '0 B';
    const k = 1024;
    const sizes = ['B', 'KB', 'MB', 'GB'];
    const i = Math.floor(Math.log(bytes) / Math.log(k));
    return `${(bytes / Math.pow(k, i)).toFixed(1)} ${sizes[i]}`;
  };

  const handleFiles = (fileList: FileList | null) => {
    if (!fileList || fileList.length === 0) return;

    const newEntries: FileEntry[] = Array.from(fileList).map((f) => ({
      file: f,
      id: `${f.name}-${Date.now()}-${Math.random()}`,
    }));

    if (multiple) {
      onFilesChange([...files, ...newEntries]);
    } else {
      onFilesChange([newEntries[0]]);
    }
  };

  const removeFile = (id: string) => {
    onFilesChange(files.filter((f) => f.id !== id));
  };

  const moveUp = (index: number) => {
    if (index === 0) return;
    const copy = [...files];
    const temp = copy[index];
    copy[index] = copy[index - 1];
    copy[index - 1] = temp;
    onFilesChange(copy);
  };

  const moveDown = (index: number) => {
    if (index === files.length - 1) return;
    const copy = [...files];
    const temp = copy[index];
    copy[index] = copy[index + 1];
    copy[index + 1] = temp;
    onFilesChange(copy);
  };

  return (
    <div>
      <input
        type="file"
        ref={fileInputRef}
        style={{ display: 'none' }}
        accept={accept}
        multiple={multiple}
        onChange={(e) => handleFiles(e.target.files)}
      />

      <div
        className={`dropzone ${isDragActive ? 'drag-active' : ''}`}
        onClick={() => fileInputRef.current?.click()}
        onDragOver={(e) => {
          e.preventDefault();
          setIsDragActive(true);
        }}
        onDragLeave={() => setIsDragActive(false)}
        onDrop={(e) => {
          e.preventDefault();
          setIsDragActive(false);
          handleFiles(e.dataTransfer.files);
        }}
      >
        <Upload className="dropzone-icon" size={36} />
        <p style={{ fontWeight: 600, marginBottom: '0.25rem' }}>{t.common.dragDropPrompt}</p>
        <p style={{ fontSize: '0.8rem', color: 'var(--text-muted)' }}>
          {accept ? accept.split(',').join(', ') : t.common.allFiles}
        </p>
      </div>

      {files.length > 0 && (
        <div style={{ marginBottom: '1.5rem' }}>
          <div
            style={{
              display: 'flex',
              justifyContent: 'space-between',
              alignItems: 'center',
              marginBottom: '0.75rem',
            }}
          >
            <span style={{ fontSize: '0.85rem', color: 'var(--text-muted)', fontWeight: 600 }}>
              {t.common.filesSelected.replace('{count}', files.length.toString())}
            </span>
            <button
              onClick={() => onFilesChange([])}
              style={{
                background: 'transparent',
                border: 'none',
                color: 'var(--danger)',
                cursor: 'pointer',
                fontSize: '0.85rem',
                display: 'flex',
                alignItems: 'center',
                gap: '0.25rem',
              }}
            >
              <Trash2 size={14} /> {t.common.clearList}
            </button>
          </div>

          <div style={{ maxHeight: '240px', overflowY: 'auto' }}>
            {files.map((item, idx) => (
              <div key={item.id} className="file-item">
                <div className="file-info">
                  <span className="file-name">{item.file.name}</span>
                  <span className="file-size">{formatSize(item.file.size)}</span>
                </div>

                <div style={{ display: 'flex', alignItems: 'center', gap: '0.4rem' }}>
                  {allowReorder && (
                    <>
                      <button
                        onClick={() => moveUp(idx)}
                        disabled={idx === 0}
                        style={{
                          background: 'none',
                          border: 'none',
                          color: idx === 0 ? 'var(--border)' : 'var(--text-muted)',
                          cursor: idx === 0 ? 'default' : 'pointer',
                        }}
                        title={t.common.moveUp}
                      >
                        <ArrowUp size={16} />
                      </button>
                      <button
                        onClick={() => moveDown(idx)}
                        disabled={idx === files.length - 1}
                        style={{
                          background: 'none',
                          border: 'none',
                          color: idx === files.length - 1 ? 'var(--border)' : 'var(--text-muted)',
                          cursor: idx === files.length - 1 ? 'default' : 'pointer',
                        }}
                        title={t.common.moveDown}
                      >
                        <ArrowDown size={16} />
                      </button>
                    </>
                  )}

                  <button
                    onClick={() => removeFile(item.id)}
                    style={{
                      background: 'none',
                      border: 'none',
                      color: 'var(--danger)',
                      cursor: 'pointer',
                    }}
                    title={t.common.remove}
                  >
                    <Trash2 size={16} />
                  </button>
                </div>
              </div>
            ))}
          </div>
        </div>
      )}
    </div>
  );
}

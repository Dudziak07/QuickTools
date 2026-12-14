import { useEffect, useRef, useState } from 'react';
import { Upload, Trash2, ArrowUp, ArrowDown, FileText } from 'lucide-react';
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
  const [previews, setPreviews] = useState<Record<string, string>>({});
  const fileInputRef = useRef<HTMLInputElement>(null);
  const t = translations[language];

  useEffect(() => {
    const nextPreviews: Record<string, string> = {};
    const createdUrls: string[] = [];

    for (const entry of files) {
      if (entry.file.type.startsWith('image/')) {
        const url = URL.createObjectURL(entry.file);
        nextPreviews[entry.id] = url;
        createdUrls.push(url);
      }
    }

    setPreviews(nextPreviews);

    return () => {
      for (const url of createdUrls) {
        URL.revokeObjectURL(url);
      }
    };
  }, [files]);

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
        role="button"
        tabIndex={0}
        onClick={() => fileInputRef.current?.click()}
        onKeyDown={(e) => {
          if (e.key === 'Enter' || e.key === ' ') {
            e.preventDefault();
            fileInputRef.current?.click();
          }
        }}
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
        <Upload className="dropzone-icon" size={32} />
        <p className="dropzone-title">{t.common.dragDropPrompt}</p>
        <p className="dropzone-accept">
          {accept ? accept.split(',').join(', ') : t.common.allFiles}
        </p>
      </div>

      {files.length > 0 && (
        <div className="file-queue">
          <div className="file-queue-header">
            <span className="file-queue-count tabular-nums">
              {t.common.filesSelected.replace('{count}', files.length.toString())}
            </span>
            <button
              type="button"
              className="btn-clear"
              onClick={() => onFilesChange([])}
            >
              <Trash2 size={14} /> {t.common.clearList}
            </button>
          </div>

          <div className="file-list">
            {files.map((item, idx) => (
              <div key={item.id} className="file-item">
                <div className="file-info">
                  {previews[item.id] ? (
                    <img
                      src={previews[item.id]}
                      alt={item.file.name}
                      className="file-thumb"
                    />
                  ) : (
                    <div className="file-thumb-placeholder">
                      <FileText size={16} />
                    </div>
                  )}

                  <div className="file-meta">
                    <span className="file-name">{item.file.name}</span>
                    <span className="file-size">{formatSize(item.file.size)}</span>
                  </div>
                </div>

                <div className="file-actions">
                  {allowReorder && (
                    <>
                      <button
                        type="button"
                        className="icon-btn"
                        onClick={() => moveUp(idx)}
                        disabled={idx === 0}
                        title={t.common.moveUp}
                        aria-label={t.common.moveUp}
                      >
                        <ArrowUp size={15} />
                      </button>
                      <button
                        type="button"
                        className="icon-btn"
                        onClick={() => moveDown(idx)}
                        disabled={idx === files.length - 1}
                        title={t.common.moveDown}
                        aria-label={t.common.moveDown}
                      >
                        <ArrowDown size={15} />
                      </button>
                    </>
                  )}

                  <button
                    type="button"
                    className="icon-btn danger"
                    onClick={() => removeFile(item.id)}
                    title={t.common.remove}
                    aria-label={t.common.remove}
                  >
                    <Trash2 size={15} />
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

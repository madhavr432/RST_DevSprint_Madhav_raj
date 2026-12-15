import { useEffect, useState } from 'react';
import { Plus, Edit2, Trash2 } from 'lucide-react';
import { subjectsApi } from '../../api/client';

const EMPTY = { name: '', code: '', description: '' };

export function SubjectsPage() {
  const [subjects, setSubjects] = useState([]);
  const [error, setError] = useState('');
  const [modalError, setModalError] = useState('');
  const [modalOpen, setModalOpen] = useState(false);
  const [editingId, setEditingId] = useState(null);
  const [form, setForm] = useState(EMPTY);
  const [saving, setSaving] = useState(false);

  async function load() {
    try {
      setError('');
      setSubjects(await subjectsApi.list());
    } catch (err) {
      setError(err.message);
    }
  }

  useEffect(() => {
    load();
  }, []);

  function openCreate() {
    setEditingId(null);
    setModalError('');
    setForm(EMPTY);
    setModalOpen(true);
  }

  function openEdit(s) {
    setEditingId(s.id);
    setModalError('');
    setForm({ name: s.name, code: s.code, description: s.description || '' });
    setModalOpen(true);
  }

  async function handleSave(e) {
    e.preventDefault();
    if (saving) return;
    setSaving(true);
    setModalError('');
    try {
      if (editingId) {
        await subjectsApi.update(editingId, form);
      } else {
        await subjectsApi.create(form);
      }
      setModalOpen(false);
      await load();
    } catch (err) {
      setModalError(err.message);
    } finally {
      setSaving(false);
    }
  }

  async function handleDelete(id) {
    if (!window.confirm('Delete this subject?')) return;
    setError('');
    try {
      await subjectsApi.remove(id);
      await load();
    } catch (err) {
      setError(err.message);
    }
  }

  return (
    <div>
      <div className="page-header">
        <div>
          <h1>Subjects</h1>
          <p>Organize your MCQ question bank and examinations by subject.</p>
        </div>
        <button type="button" className="btn btn-primary" onClick={openCreate}>
          <Plus size={16} /> Add Subject
        </button>
      </div>

      {error && <div className="alert alert-error">{error}</div>}

      <div className="card">
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Code</th>
                <th>Name</th>
                <th>Description</th>
                <th>Questions</th>
                <th>Created By</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              {subjects.map((s) => (
                <tr key={s.id}>
                  <td><span className="badge badge-info">{s.code}</span></td>
                  <td><strong>{s.name}</strong></td>
                  <td>{s.description || '—'}</td>
                  <td>{s.questionCount}</td>
                  <td>{s.createdByName}</td>
                  <td className="row-actions">
                    <button type="button" className="btn btn-outline btn-sm" onClick={() => openEdit(s)}>
                      <Edit2 size={14} /> Edit
                    </button>
                    <button type="button" className="btn btn-danger btn-sm" onClick={() => handleDelete(s.id)}>
                      <Trash2 size={14} /> Delete
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      {modalOpen && (
        <div className="modal-backdrop">
          <div className="modal">
            <div className="modal-header">
              <h2>{editingId ? 'Edit Subject' : 'Create Subject'}</h2>
              <button type="button" className="btn btn-outline btn-sm" onClick={() => setModalOpen(false)}>
                Close
              </button>
            </div>
            {modalError && <div className="alert alert-error">{modalError}</div>}
            <form onSubmit={handleSave}>
              <div className="form-grid">
                <div className="field">
                  <label>Subject Name</label>
                  <input required value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} />
                </div>
                <div className="field">
                  <label>Code</label>
                  <input
                    required
                    value={form.code}
                    onChange={(e) => setForm({ ...form, code: e.target.value })}
                    placeholder="e.g. DOTNET101"
                  />
                </div>
              </div>
              <div className="field">
                <label>Description</label>
                <textarea
                  rows={3}
                  value={form.description}
                  onChange={(e) => setForm({ ...form, description: e.target.value })}
                />
              </div>
              <div className="row-actions" style={{ justifyContent: 'flex-end' }}>
                <button type="button" className="btn btn-outline" onClick={() => setModalOpen(false)}>
                  Cancel
                </button>
                <button type="submit" className="btn btn-primary" disabled={saving}>
                  {saving ? 'Saving...' : 'Save Subject'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}

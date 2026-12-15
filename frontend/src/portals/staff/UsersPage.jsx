import { useEffect, useState } from 'react';
import { Plus, Edit2 } from 'lucide-react';
import { usersApi } from '../../api/client';
import { formatLocalDateTime } from '../../utils/dateTime';

const EMPTY_FORM = {
  fullName: '',
  email: '',
  password: '',
  role: 'Student',
  isActive: true,
};

export function UsersPage() {
  const [users, setUsers] = useState([]);
  const [roleFilter, setRoleFilter] = useState('');
  const [error, setError] = useState('');
  const [modalError, setModalError] = useState('');
  const [modalOpen, setModalOpen] = useState(false);
  const [editingId, setEditingId] = useState(null);
  const [form, setForm] = useState(EMPTY_FORM);
  const [saving, setSaving] = useState(false);

  async function loadUsers() {
    try {
      setError('');
      const qs = roleFilter ? `?role=${roleFilter}` : '';
      const data = await usersApi.list(qs);
      setUsers(data);
    } catch (err) {
      setError(err.message);
    }
  }

  useEffect(() => {
    loadUsers();
  }, [roleFilter]);

  function openCreate() {
    setEditingId(null);
    setModalError('');
    setForm(EMPTY_FORM);
    setModalOpen(true);
  }

  function openEdit(u) {
    setEditingId(u.id);
    setModalError('');
    setForm({
      fullName: u.fullName,
      email: u.email,
      password: '',
      role: u.role,
      isActive: u.isActive,
    });
    setModalOpen(true);
  }

  async function handleSave(e) {
    e.preventDefault();
    setSaving(true);
    setModalError('');
    try {
      if (editingId) {
        const payload = {
          fullName: form.fullName,
          email: form.email,
          role: form.role,
          isActive: form.isActive,
          ...(form.password ? { password: form.password } : {}),
        };
        await usersApi.update(editingId, payload);
      } else {
        await usersApi.create(form);
      }
      setModalOpen(false);
      await loadUsers();
    } catch (err) {
      setModalError(err.message);
    } finally {
      setSaving(false);
    }
  }

  async function toggleStatus(u) {
    try {
      setError('');
      await usersApi.setStatus(u.id, !u.isActive);
      await loadUsers();
    } catch (err) {
      setError(err.message);
    }
  }

  return (
    <div>
      <div className="page-header">
        <div>
          <h1>User Management</h1>
          <p>Create, update, and activate/deactivate Administrator, Examiner, and Student accounts.</p>
        </div>
        <div className="row-actions">
          <select value={roleFilter} onChange={(e) => setRoleFilter(e.target.value)}>
            <option value="">All Roles</option>
            <option value="Administrator">Administrator</option>
            <option value="Examiner">Examiner</option>
            <option value="Student">Student</option>
          </select>
          <button type="button" className="btn btn-primary" onClick={openCreate}>
            <Plus size={16} /> Add User
          </button>
        </div>
      </div>

      {error && <div className="alert alert-error">{error}</div>}

      <div className="card">
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Name</th>
                <th>Email</th>
                <th>Role</th>
                <th>Status</th>
                <th>Created</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              {users.map((u) => (
                <tr key={u.id}>
                  <td><strong>{u.fullName}</strong></td>
                  <td>{u.email}</td>
                  <td><span className="badge badge-primary">{u.role}</span></td>
                  <td>
                    <span className={`badge ${u.isActive ? 'badge-success' : 'badge-danger'}`}>
                      {u.isActive ? 'Active' : 'Deactivated'}
                    </span>
                  </td>
                  <td>{formatLocalDateTime(u.createdAtUtc)}</td>
                  <td className="row-actions">
                    <button type="button" className="btn btn-outline btn-sm" onClick={() => openEdit(u)}>
                      <Edit2 size={14} /> Edit
                    </button>
                    <button type="button" className="btn btn-outline btn-sm" onClick={() => toggleStatus(u)}>
                      {u.isActive ? 'Deactivate' : 'Activate'}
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
              <h2>{editingId ? 'Edit User' : 'Create User'}</h2>
              <button type="button" className="btn btn-outline btn-sm" onClick={() => setModalOpen(false)}>
                Close
              </button>
            </div>
            {modalError && <div className="alert alert-error">{modalError}</div>}
            <form onSubmit={handleSave}>
              <div className="field">
                <label>Full Name</label>
                <input
                  required
                  value={form.fullName}
                  onChange={(e) => setForm({ ...form, fullName: e.target.value })}
                />
              </div>
              <div className="field">
                <label>Email</label>
                <input
                  type="email"
                  required
                  value={form.email}
                  onChange={(e) => setForm({ ...form, email: e.target.value })}
                />
              </div>
              <div className="form-grid">
                <div className="field">
                  <label>Role</label>
                  <select value={form.role} onChange={(e) => setForm({ ...form, role: e.target.value })}>
                    <option value="Student">Student</option>
                    <option value="Examiner">Examiner</option>
                    <option value="Administrator">Administrator</option>
                  </select>
                </div>
                <div className="field">
                  <label>{editingId ? 'New Password (optional)' : 'Password'}</label>
                  <input
                    type="password"
                    required={!editingId}
                    minLength={6}
                    value={form.password}
                    onChange={(e) => setForm({ ...form, password: e.target.value })}
                  />
                </div>
              </div>
              <label className="checklist-item" style={{ marginBottom: '1rem' }}>
                <input
                  type="checkbox"
                  checked={form.isActive}
                  onChange={(e) => setForm({ ...form, isActive: e.target.checked })}
                />
                <span>Account Active</span>
              </label>
              <div className="row-actions" style={{ justifyContent: 'flex-end' }}>
                <button type="button" className="btn btn-outline" onClick={() => setModalOpen(false)}>
                  Cancel
                </button>
                <button type="submit" className="btn btn-primary" disabled={saving}>
                  {saving ? 'Saving...' : 'Save User'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}

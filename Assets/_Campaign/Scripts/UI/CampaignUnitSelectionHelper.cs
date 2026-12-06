using System.Collections.Generic;

namespace Apradh.Campaign
{
    /// <summary>
    /// Tracks individual unit card IDs selected via WhatsApp-style Long-Press multi-select.
    /// </summary>
    public class CampaignUnitSelectionHelper
    {
        private readonly HashSet<string> _selectedIds = new HashSet<string>();

        public bool IsActive => _selectedIds.Count > 0;
        public int Count => _selectedIds.Count;

        public void BeginOrSelect(string instanceId)
        {
            if (!string.IsNullOrEmpty(instanceId))
            {
                _selectedIds.Add(instanceId);
            }
        }

        public void Toggle(string instanceId)
        {
            if (string.IsNullOrEmpty(instanceId))
            {
                return;
            }

            if (!_selectedIds.Add(instanceId))
            {
                _selectedIds.Remove(instanceId);
            }
        }

        public bool IsSelected(string instanceId)
        {
            return !string.IsNullOrEmpty(instanceId) && _selectedIds.Contains(instanceId);
        }

        public void CopySelectedIds(List<string> results)
        {
            results.Clear();
            foreach (string id in _selectedIds)
            {
                results.Add(id);
            }
        }

        public void PruneMissing(CampaignUnitRoster roster)
        {
            if (roster == null || _selectedIds.Count == 0)
            {
                return;
            }

            List<string> toRemove = null;
            foreach (string id in _selectedIds)
            {
                bool found = false;
                for (int i = 0; i < roster.Units.Count; i++)
                {
                    if (roster.Units[i] != null && roster.Units[i].instanceId == id)
                    {
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    if (toRemove == null) toRemove = new List<string>();
                    toRemove.Add(id);
                }
            }

            if (toRemove != null)
            {
                for (int i = 0; i < toRemove.Count; i++)
                {
                    _selectedIds.Remove(toRemove[i]);
                }
            }
        }

        public void Clear()
        {
            _selectedIds.Clear();
        }
    }
}

using Eremite;
using Eremite.Services;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ATS.RenameVillager;

// The game uses InputFieldKeysBlocker for TMP fields. UniverseLib uses uGUI.
internal sealed class NameInputLock : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerClickHandler
{
    private IInputService _service;

    public void OnSelect(BaseEventData data) => Acquire();

    public void OnPointerClick(PointerEventData data)
    {
        // Enter ends editing but can leave this field selected.
        if (data.button == PointerEventData.InputButton.Left) Acquire();
    }

    private void Acquire()
    {
        if (_service != null || !VillagerUI.Available) return;
        _service = MB.InputService;
        _service?.LockInput(this);
    }

    public void OnDeselect(BaseEventData data) => Release();
    private void OnDisable() => Release();

    internal void Release()
    {
        var service = _service;
        _service = null;
        service?.ReleaseInput(this);
    }
}

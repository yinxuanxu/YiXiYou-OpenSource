using UnityEngine;
using Zaomeng.Systems.Save;

namespace Zaomeng.Systems.Interaction
{
    /// <summary>
    /// 《忆西游》通用世界交互接口。
    /// </summary>
    public interface IInteractable
    {
        string InteractableId { get; }
        string DisplayName { get; }
        string PromptText { get; }
        Vector3 InteractPosition { get; }
        float InteractRadius { get; }
        float MaxVerticalDelta { get; }
        int Priority { get; }
        string AbilityGate { get; }
        bool IsInteractableActive { get; }

        bool CanInteract(GameObject interactor, out string lockedReason);
        void Interact(GameObject interactor);
    }
}

// Stores the visual and audio effect prefabs used during gameplay.

using UnityEngine;

namespace ConveyorSort
{
    [CreateAssetMenu(fileName = "FxConfig", menuName = "Scriptable Objects/FxConfig")]
    public class FxConfig : ScriptableObject
    {
        [SerializeField] private VisualFx _pickUpVfx;
        [SerializeField] private VisualFx _itemInsertVfx;
        [SerializeField] private SoundFx _pickUpSfx;
        [SerializeField] private SoundFx _holderReloadSfx;
        [SerializeField] private SoundFx _itemFlySfx;
        [SerializeField] private SoundFx _insertItemSfx;
        [SerializeField] private SoundFx _failSfx;
        
        public VisualFx PickUpVfx => _pickUpVfx;
        public VisualFx ItemInsertVfx => _itemInsertVfx;
        public SoundFx PickUpSfx => _pickUpSfx;
        public SoundFx HolderReloadSfx => _holderReloadSfx;
        public SoundFx ItemFlySfx => _itemFlySfx;
        public SoundFx InsertItemSfx => _insertItemSfx;
        public SoundFx FailSfx => _failSfx;
    }
}

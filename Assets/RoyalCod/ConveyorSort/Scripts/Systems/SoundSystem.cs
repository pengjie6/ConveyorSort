// Plays gameplay sound effects in response to global game events.

using UnityEngine;

namespace ConveyorSort
{
    public class SoundSystem : MonoBehaviour
    {
        private void OnEnable()
        {
            GameEvents.ItemFly += OnItemFly;
            GameEvents.PickUpSet += OnPickUpSet;
            GameEvents.ReloadHolder += OnReloadHolder;
            GameEvents.SumpOverflow += OnSumpOverflow;
        }

        private void OnDisable()
        {
            GameEvents.ItemFly -= OnItemFly;
            GameEvents.PickUpSet -= OnPickUpSet;
            GameEvents.ReloadHolder -= OnReloadHolder;
            GameEvents.SumpOverflow -= OnSumpOverflow;
        }

        private void OnSumpOverflow()
        {
            Factory.SpawnSound(SoundType.FailSound);
        }
        
        private void OnItemFly()
        {
            Factory.SpawnSound(SoundType.ItemFlySound);
        }
        
        private void OnPickUpSet()
        {
            Factory.SpawnSound(SoundType.PickUpSound);
        }
        
        private void OnReloadHolder()
        {
            Factory.SpawnSound(SoundType.HolderReloadSound);
        }
    }
}

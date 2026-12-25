// Provides reusable queue-based pooling for Unity components.

using System.Collections.Generic;
using UnityEngine;

namespace ConveyorSort
{
    public class Pool<T> : MonoBehaviour where T : Component
    {
        [SerializeField] protected T prefab;

        private readonly Queue<T> _items = new();
        private readonly HashSet<T> _pooledItems = new();

        public virtual void Initialize(T prefab)
        {
            this.prefab = prefab;
        }

        public virtual T Get()
        {
            T item = null;

            
            while (_items.Count > 0 && !item)
                item = _items.Dequeue();

            if (!item)
                item = Instantiate(prefab);

            _pooledItems.Remove(item);
            item.transform.SetParent(transform, false);
            item.gameObject.SetActive(true);

            return item;
        }

        public virtual void Put(T item)
        {
            if (!item || _pooledItems.Contains(item))
                return;

            
            
            item.transform.SetParent(transform, false);
            item.gameObject.SetActive(false);

            _items.Enqueue(item);
            _pooledItems.Add(item);
        }
    }
}

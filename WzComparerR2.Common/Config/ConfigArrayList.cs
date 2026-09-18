using System;
using System.Collections.Generic;
using System.Text;
using System.Configuration;

namespace WzComparerR2.Config
{
    public class ConfigArrayList<T> : ConfigurationElementCollection, IEnumerable<T>
    {
        public T this[int index]
        {
            get { return ((ItemElement)base.BaseGet(index)).Value; }
            set
            {
                base.BaseRemoveAt(index);
                base.BaseAdd(index, new ItemElement() { Value = value });
            }
        }

        public void Add(T item)
        {
            base.BaseAdd(new ItemElement() { Value = item }, false);
        }

        public void Insert(int index, T item)
        {
            base.BaseAdd(index, new ItemElement() { Value = item });
        }

        public void RemoveAt(int index)
        {
            base.BaseRemoveAt(index);
        }

        public bool Remove(T item)
        {
            int index = this.IndexOf(item);
            if (index > -1)
            {
                base.BaseRemoveAt(index);
                return true;
            }
            return false;
        }

        public int IndexOf(T item)
        {
            for (int i = 0; i < Count; i++)
            {
                if (object.Equals(((ItemElement)base.BaseGet(i)).Value, item))
                {
                    return i;
                }
            }
            return -1;
        }

        public void Clear()
        {
            base.BaseClear();
        }

        protected override ConfigurationElement CreateNewElement()
        {
            return new ItemElement();
        }

        protected override object GetElementKey(ConfigurationElement element)
        {
            return element;
        }

        public new IEnumerator<T> GetEnumerator()
        {
            for (int i = 0; i < Count; i++)
            {
                yield return ((ItemElement)base.BaseGet(i)).Value;
            }
        }

        protected override string ElementName
        {
            get { return "item"; }
        }

        public class ItemElement : ConfigurationElement
        {
            public ItemElement()
            {
                this.Hash = Guid.NewGuid();
            }

            [ConfigurationProperty("hash", IsRequired = true)]
            public Guid Hash
            {
                get { return (Guid)this["hash"]; }
                set { this["hash"] = value; }
            }

            [ConfigurationProperty("value", IsRequired = true)]
            public T Value
            {
                get { return (T)this["value"]; }
                set { this["value"] = value; }
            }
        }
    }
}

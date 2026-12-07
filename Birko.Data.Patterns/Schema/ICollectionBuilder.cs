namespace Birko.Data.Patterns.Schema
{
    public interface ICollectionBuilder
    {
        /// <remarks>
        /// No column default (TASK-298, the user's decision): a <c>defaultValue</c> was accepted here and dropped by every
        /// builder, and nothing on the model side declares one either. Set a value in a data step of the migration.
        /// </remarks>
        ICollectionBuilder WithField(string name, FieldType type,
            bool isPrimary = false, bool isUnique = false,
            bool isRequired = false, int? maxLength = null,
            int? precision = null, int? scale = null,
            bool isAutoIncrement = false);

        ICollectionBuilder WithField(FieldDescriptor field);

        /// <summary>
        /// Terminal operation that applies the accumulated collection definition. Providers that
        /// create collections eagerly (e.g. schemaless stores whose CreateCollection already ran)
        /// keep the default no-op; providers that must know all fields before creating (e.g. SQL,
        /// which emits a single CREATE TABLE) override this. A migration must call <c>Build()</c> to
        /// finish a <c>CreateCollection(...).WithField(...)</c> chain — without it the SQL builder
        /// never executes (see CODE-REVIEW-AUDIT CR-C14). A migration runner fails a
        /// migration that leaves a chain unbuilt, before recording it (TASK-627, <see cref="SchemaBuildLedger"/>).
        /// </summary>
        void Build() { }
    }
}

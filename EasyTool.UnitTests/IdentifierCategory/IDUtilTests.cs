using Xunit;
using EasyTool.IdentifierCategory;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Diagnostics;

namespace EasyTool.Tests
{
    
    public class IdUtilTests
    {
        [Fact]
        public void NextSequenceUUID_AreGreaterThan()
        {
            var uuid1 = IdUtil.UUID(UUIDStyle.Sequence);
            Thread.Sleep(10);
            var uuid2 = IdUtil.UUID(UUIDStyle.Sequence);

            Assert.True(string.Compare(uuid1.ToString(), uuid2.ToString(), StringComparison.Ordinal) < 0);
        }

        [Fact]
        public void SnowflakeId_ShouldBePositive()
        {
            // Test current time
            var id1 = IdUtil.SnowflakeId();
            Assert.True(id1 > 0, $"Current time ID should be positive, but got: {id1}");

            // Test multiple IDs to ensure consistency
            for (int i = 0; i < 100; i++)
            {
                var id = IdUtil.SnowflakeId();
                Assert.True(id > 0, $"ID {i} should be positive, but got: {id}");
            }
        }

        [Fact]
        public void SnowflakeId_ShouldBeUnique()
        {
            // Generate multiple IDs and check uniqueness
            var ids = new HashSet<long>();
            for (int i = 0; i < 1000; i++)
            {
                var id = IdUtil.SnowflakeId();
                Assert.True(ids.Add(id), $"Duplicate ID detected: {id}");
            }
        }

        [Fact]
        public void SnowflakeIdGenerator_ShouldHandleFutureDates()
        {
            // Test with a custom timestamp function simulating 2026-11-30 14:40:48 (after the old overflow point)
            var generator = new SnowflakeIdGenerator(1, 1, 0);
            var futureDate = new DateTime(2026, 11, 30, 14, 40, 48, DateTimeKind.Utc);
            generator.CustomTimestampFunc = () => (futureDate.Ticks / TimeSpan.TicksPerMillisecond);

            var id = generator.NextId();
            Assert.True(id > 0, $"Future date (2026-11-30) ID should be positive, but got: {id}");

            // Test even further in the future (2030)
            var farFutureDate = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            generator.CustomTimestampFunc = () => (farFutureDate.Ticks / TimeSpan.TicksPerMillisecond);

            var id2 = generator.NextId();
            Assert.True(id2 > 0, $"Far future date (2030) ID should be positive, but got: {id2}");
        }

        [Fact]
        public void SnowflakeIdGenerator_ParseShouldWork()
        {
            var generator = new SnowflakeIdGenerator(5, 3, 0);
            var id = generator.NextId();

            var info = SnowflakeIdGenerator.Parse(id);

            Assert.Equal(5, info.WorkerId);
            Assert.Equal(3, info.DataCenterId);
            Assert.True(info.Timestamp > 0);
        }
    }
}
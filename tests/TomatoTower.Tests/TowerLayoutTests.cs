using TomatoTower.Core;

namespace TomatoTower.Tests;

public class TowerLayoutTests
{
    const double W = 300, H = 480;

    [Fact]
    public void No_blocks_gives_an_empty_tower()
    {
        Assert.Empty(TowerLayout.Compute(0, W, H));
    }

    [Fact]
    public void First_block_sits_on_the_bottom_at_full_size()
    {
        var b = Assert.Single(TowerLayout.Compute(1, W, H));
        Assert.Equal(H, b.Y + b.Height, 6);
        Assert.Equal(TowerLayout.BlockHeight, b.Height);
        Assert.Equal(W * TowerLayout.WidthFraction, b.Width, 6);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(10)]
    [InlineData(40)]   // more than fit at full size
    public void Blocks_stack_upward_without_overlapping_and_stay_inside_the_area(int count)
    {
        var blocks = TowerLayout.Compute(count, W, H);
        Assert.Equal(count, blocks.Count);
        for (int i = 0; i < count; i++)
        {
            var b = blocks[i];
            Assert.InRange(b.X, 0, W - b.Width);
            Assert.InRange(b.Y, -1e-9, H - b.Height + 1e-9);
            if (i > 0) Assert.True(b.Y + b.Height <= blocks[i - 1].Y + 1e-9, $"block {i} overlaps the one below");
        }
    }

    [Fact]
    public void A_tall_tower_shrinks_to_fill_the_area_exactly()
    {
        var blocks = TowerLayout.Compute(40, W, H);
        Assert.True(blocks[0].Height < TowerLayout.BlockHeight);
        Assert.Equal(0, blocks[^1].Y, 6);              // the top block touches the top
        Assert.Equal(H, blocks[0].Y + blocks[0].Height, 6);
    }

    [Fact]
    public void Small_blocks_for_the_mini_tower_keep_the_same_proportions()
    {
        var blocks = TowerLayout.Compute(2, 44, 68, blockHeight: 8);
        Assert.Equal(8, blocks[0].Height);
        double gap = 8 * TowerLayout.Gap / TowerLayout.BlockHeight;
        Assert.Equal(68 - 2 * 8 - gap, blocks[1].Y, 6);
        Assert.Equal(44 * TowerLayout.WidthFraction, blocks[0].Width, 6);
    }

    [Fact]
    public void Minimum_slots_give_a_young_tower_its_full_height_shape()
    {
        // Big blocks, laid out for an 8-block day: 3 blocks today still use 8-slot sizing.
        var slots = TowerLayout.Slots(3, W, H, blockHeight: 96, minSlots: 8);
        var blocks = TowerLayout.Compute(3, W, H, blockHeight: 96, minSlots: 8);
        Assert.Equal(8, slots.Count);
        Assert.Equal(slots.Take(3), blocks);
        Assert.Equal(0, slots[^1].Y, 6);                        // the 8 slots fill the area
        Assert.True(blocks[0].Height > TowerLayout.BlockHeight); // bigger than the old 40
        Assert.Equal(blocks[0], TowerLayout.Compute(5, W, H, 96, 8)[0]); // blocks don't move as the day goes on
    }

    [Fact]
    public void Past_the_minimum_the_tower_shrinks_to_fit_as_before()
    {
        var ten = TowerLayout.Slots(10, W, H, blockHeight: 96, minSlots: 8);
        Assert.Equal(10, ten.Count);
        Assert.Equal(0, ten[^1].Y, 6);
        Assert.True(ten[0].Height < TowerLayout.Slots(8, W, H, 96, 8)[0].Height);
    }

    [Fact]
    public void Big_blocks_never_grow_past_their_largest_size()
    {
        var b = TowerLayout.Compute(1, W, 2000, blockHeight: 96, minSlots: 8)[0];
        Assert.Equal(96, b.Height);
    }

    [Fact]
    public void The_same_count_always_gives_the_same_tower_and_adding_a_block_keeps_the_rest()
    {
        var five = TowerLayout.Compute(5, W, H);
        Assert.Equal(five, TowerLayout.Compute(5, W, H));
        Assert.Equal(five, TowerLayout.Compute(6, W, H).Take(5));
    }
}
